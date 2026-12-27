using Lab;
using Rill;
using static System.Buffers.Binary.BinaryPrimitives;
using static System.Diagnostics.Stopwatch;

// Deadline cohorts, stalled readers, active probes, then full slot reuse.
// Only the storm runs client and server in one process.
static class StormLab
{
    const int N = 2048;
    const int SlowEvery = 128;
    static readonly byte[] Body = new byte[4 << 20];
    static readonly byte[] Ack = [1];

    sealed class Cohort
    {
        public readonly long[] Lateness = new long[N];
        public int Fired, Blocked, Armed;
    }

    struct Session(Cohort group)
    {
        public readonly Cohort Group = group;
        public int Id;
        public long Due;
    }

    readonly struct Protocol : IProtocol<Session>
    {
        public static void OnRead(ref ConnectionContext c, ref Session s, ReadOnlySpan<byte> input)
        {
            if (input[0] == 1) { c.Consume(1); c.Write(Ack); return; }
            if (input.Length < 13) return;
            s.Id = ReadInt32BigEndian(input[1..]);
            s.Due = ReadInt64BigEndian(input[5..]);
            c.Consume(13);
            c.PauseReads();
            c.ScheduleAt(s.Due + Frequency, 1);
            for (int j = 0; j < 16; j++) c.ScheduleAt(s.Due + (j + 2) * Frequency, 1);
            c.ScheduleAt(s.Due, 1);
            if (s.Id % SlowEvery == 0)
            {
                // Loopback autotuning can otherwise buffer the full 4 MiB.
                bool linux = OperatingSystem.IsLinux();
                Native.Option(c.DangerousGetSocketHandle(), linux ? 1 : 65535, linux ? 7 : 0x1001, 16384);
                c.Write(Body);
            }
            Interlocked.Increment(ref s.Group.Armed);
        }

        public static void OnTimer(ref ConnectionContext c, ref Session s, int timerId)
        {
            long late = GetTimestamp() - s.Due;
            if (timerId != 1 || late < 0 || Interlocked.Exchange(ref s.Group.Lateness[s.Id], late) != -1)
                throw new IOException("Early or duplicate dispatch");
            if (s.Id % SlowEvery == 0)
            {
                if (c.PendingBytes != 0) Interlocked.Increment(ref s.Group.Blocked);
                c.Abort();
            }
            else { c.Write(Ack); c.Close(); }
            Interlocked.Increment(ref s.Group.Fired);
        }
    }

    static void Check(bool ok)
    {
        if (!ok) throw new IOException("Storm invariant failed");
    }

    internal static void Run()
    {
        Console.WriteLine("index,policy,run,clients,callbacks,blocked,late_p50_us,late_p99_us,late_max_us,probes,probe_p99_us,probe_max_us,steals");
        Span<byte> arm = stackalloc byte[13];
        arm.Clear();
        foreach (var index in Enum.GetValues<TimerIndex>())
            foreach (var policy in new[] { Scheduling.Balanced, Scheduling.Steal })
            {
                var group = new Cohort();
                using var server = new Server<Protocol, Session>(
                    new Options { Workers = 2, Policy = policy, ConnectionTimers = index }, () => new Session(group));
                using var probe = new Peer(server.Port);
                probe.Send(Ack);
                probe.Expect(Ack);
                for (int run = 1; run <= 4; run++)
                {
                    var peers = new List<Peer>();
                    var latency = new Histogram();
                    var baseline = server.Stats;
                    try
                    {
                        group.Fired = group.Blocked = group.Armed = 0;
                        Array.Fill(group.Lateness, -1);
                        for (int i = 0; i < N; i++) peers.Add(new Peer(server.Port));
                        long due = GetTimestamp() + Frequency;
                        WriteInt64BigEndian(arm[5..], due);
                        for (int i = 0; i < N; i++)
                        {
                            WriteInt32BigEndian(arm[1..], i);
                            peers[i].Send(arm);
                        }
                        Check(SpinWait.SpinUntil(() => Volatile.Read(ref group.Armed) == N, 2000) && GetTimestamp() < due);
                        while (GetTimestamp() < due - Frequency / 20) Thread.Sleep(1);
                        while (Volatile.Read(ref group.Fired) < N || GetTimestamp() < due + Frequency / 20)
                        {
                            long ts = GetTimestamp();
                            Check(ts < due + 5 * Frequency);
                            probe.Send(Ack);
                            probe.Expect(Ack);
                            latency.Add(GetTimestamp() - ts);
                        }
                        for (int i = 0; i < N; i++) if (i % SlowEvery != 0) peers[i].Expect(Ack);
                        Check(SpinWait.SpinUntil(() => server.Stats.Active == 1, 5000));
                        var stats = server.Stats;
                        Array.Sort(group.Lateness);
                        if (group.Fired != N || group.Blocked != N / SlowEvery || group.Lateness[0] < 0 ||
                            stats.Faults != 0 || stats.Rejected != 0 || server.Failure != null)
                            throw new IOException($"Storm {index} {policy} #{run} fired={group.Fired} blocked={group.Blocked} " +
                                $"min={group.Lateness[0]} stats={stats}", server.Failure);
                        double us = 1e6 / Frequency;
                        Console.WriteLine(string.Join(",", index, policy, run, N, group.Fired, group.Blocked,
                            group.Lateness[N / 2 - 1] * us, group.Lateness[(N * 99 + 99) / 100 - 1] * us,
                            group.Lateness[^1] * us, latency.Count, latency.P(990), latency.Max, stats.Steals - baseline.Steals));
                    }
                    finally { foreach (var p in peers) p.Dispose(); }
                }
            }
    }
}
