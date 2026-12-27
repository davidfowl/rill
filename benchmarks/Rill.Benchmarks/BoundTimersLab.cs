using System.Buffers.Binary;
using Lab;
using Rill;
using static System.Diagnostics.Stopwatch;

// A burst of simultaneous deadlines is deliberately hard on a single event loop.
// Measure arrival at the callback and check that every push reaches its own peer.
static class BoundTimersLab
{
    const int Clients = 128, Ticks = 100;
    static readonly long Period = Frequency / 50;

    struct Pulse(long[] lateness)
    {
        public readonly long[] Lateness = lateness;
        public readonly byte[] Frame = new byte[8];
        public int Id, Tick;
        public long Due;
    }

    readonly struct Heartbeat : IProtocol<Pulse>
    {
        public static void OnRead(ref ConnectionContext c, ref Pulse state, ReadOnlySpan<byte> input)
        {
            if (input.Length < 12) return;
            state.Id = BinaryPrimitives.ReadInt32BigEndian(input);
            state.Due = BinaryPrimitives.ReadInt64BigEndian(input[4..]);
            c.Consume(12);
            c.PauseReads();
            c.ScheduleAt(state.Due, 1);
        }

        public static void OnTimer(ref ConnectionContext c, ref Pulse state, int timerId)
        {
            state.Lateness[state.Id * Ticks + state.Tick] = GetTimestamp() - state.Due;
            BinaryPrimitives.WriteInt32BigEndian(state.Frame, state.Id);
            BinaryPrimitives.WriteInt32BigEndian(state.Frame.AsSpan(4), state.Tick++);
            c.Write(state.Frame);
        }

        public static void OnWritable(ref ConnectionContext c, ref Pulse state)
        {
            if (state.Tick == Ticks) c.Close();
            else c.ScheduleAt(state.Due += Period, 1);
        }
    }

    public static void Run()
    {
        Console.WriteLine("run,clients,ticks,hz,callbacks,p50_us,p99_us,max_us,late_periods");
        for (int pass = 1; pass <= 3; pass++) Measure(pass);
    }

    static void Measure(int pass)
    {
        long[] late = new long[Clients * Ticks];
        Array.Fill(late, -1);
        using var server = new Server<Heartbeat, Pulse>(new Options
        {
            Workers = 1,
            ConnectionTimers = Enum.Parse<TimerIndex>(Environment.GetEnvironmentVariable("RILL_TIMERS") ?? "Heap")
        },
            createState: () => new Pulse(late));
        var peers = new List<Peer>();
        try
        {
            for (int i = 0; i < Clients; i++) peers.Add(new Peer(server.Port));
            Span<byte> request = stackalloc byte[12];
            Span<byte> reply = stackalloc byte[8];
            long start = GetTimestamp() + Frequency / 4;
            BinaryPrimitives.WriteInt64BigEndian(request[4..], start);
            for (int i = 0; i < Clients; i++)
            {
                BinaryPrimitives.WriteInt32BigEndian(request, i);
                peers[i].Send(request);
            }
            if (GetTimestamp() >= start) throw new TimeoutException("Clients missed initial deadline");
            for (int t = 0; t < Ticks; t++)
                for (int i = 0; i < Clients; i++)
                {
                    peers[i].Read(reply);
                    if (BinaryPrimitives.ReadInt32BigEndian(reply) != i || BinaryPrimitives.ReadInt32BigEndian(reply[4..]) != t)
                        throw new IOException("Incorrect heartbeat ID or sequence");
                }
            if (!SpinWait.SpinUntil(() => server.Stats.Active == 0, 5000)) throw new TimeoutException("Close");
            server.Dispose();
            Array.Sort(late);
            if (late[0] < 0 || server.Stats.Faults != 0 || server.Failure != null ||
                server.Stats.WrittenBytes != late.Length * 8L) throw new IOException("Timer validation failed");
            double us = 1e6 / Frequency;
            Console.WriteLine(string.Join(",", pass, Clients, Ticks, 50, late.Length,
                (late[late.Length / 2 - 1] * us).ToString("F1"),
                (late[late.Length * 99 / 100 - 1] * us).ToString("F1"),
                (late[^1] * us).ToString("F1"), late.Count(value => value >= Period)));
        }
        finally { foreach (var peer in peers) peer.Dispose(); }
    }
}
