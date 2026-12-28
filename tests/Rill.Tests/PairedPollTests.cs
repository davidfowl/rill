#if RILL_POLL_PAIR
using System.Diagnostics;
using Lab;
using Rill;

internal static class PairedPollTests
{
    static readonly byte[] Body = new byte[1024 * 1024];
    static void Check(bool ok)
    {
        if (!ok) throw new InvalidOperationException("Paired poll invariant");
    }

    sealed class Session : IProtocol
    {
        int worker;
        void Owner() => Check(worker == Environment.CurrentManagedThreadId);

        public void OnOpen(ref ConnectionContext c)
        {
            worker = Environment.CurrentManagedThreadId;
            c.Write("hi"u8.ToArray());
        }
        public void OnRead(ref ConnectionContext c, ReadOnlySpan<byte> input)
        {
            Owner();
            Check(!c.ReadsPaused);
            if (input.Length < 2) return;
            Check(input[1] == 10);
            c.Consume(2);
            switch (input[0])
            {
                case (byte)'B': c.Write(Body); break;
                case (byte)'T':
                    c.PauseReads();
                    c.ScheduleAt(0, 9);
                    Check(c.CancelTimer(9));
                    c.ScheduleAfter(TimeSpan.FromMilliseconds(1), 7);
                    break;
                default: c.Write(input[..2].ToArray()); break;
            }
        }
        public void OnTimer(ref ConnectionContext c, int id)
        {
            Owner();
            Check(c.ReadsPaused && id == 7);
            c.ResumeReads();
            c.Write("tick"u8.ToArray());
        }
        public void OnWritable(ref ConnectionContext c) => Owner();
        public void OnClose(ref ConnectionContext c) => Owner();
    }

    internal static void Run()
    {
        if (!OperatingSystem.IsLinux()) return;
        var inbox = new PairedPoll.Inbox(2);
        long a = 0x100000001, b = 0x200000002, next = 0x300000001;
        Span<long> keys = stackalloc long[2];
        Check(inbox.Offer(a) && inbox.Offer(b) && !inbox.Offer(a | PairedPoll.Terminal));
        Check(!inbox.Offer(a) && inbox.Take(keys[..1]) == 1 && keys[0] == (a | PairedPoll.Terminal));
        Check(inbox.Offer(a | PairedPoll.Terminal) && !inbox.Offer(next));
        Check(inbox.Take(keys) == 2 && keys[0] == b && keys[1] == next && inbox.Empty);

        CheckPrefix();
        foreach (string trial in new[] { "level", "edge", "short", "pair-level", "pair-edge", "pair-short",
            "edge-prefix", "short-prefix" })
        {
            using var server = Server.StartProtocol(() => new Session(), new Options {
                Workers = 2, MaxConnections = 128, PollTrial = trial, FinishReadyBatch = true,
                ConnectionTimers = TimerIndex.HierarchicalWheel, MaxInputBytes = 512 });
            using var first = new Peer(server.Port);
            using var other = new Peer(server.Port);
            first.Expect("hi"u8);
            other.Expect("hi"u8);

            // One owner stalls in application code. The other must keep
            // servicing new requests even if its peer was the last poller.
            using var entered = new ManualResetEventSlim();
            using var release = new ManualResetEventSlim();
            server.ScheduleAt(0, () => { entered.Set(); Check(release.Wait(5000)); }, 0);
            try
            {
                Check(entered.Wait(3000));
                first.Send("F\n"u8);
                Native.Check(Native.shutdown(first.Fd, 1));
                other.Send("T\nA\n"u8);
                other.Expect("tickA\n"u8);
            }
            finally { release.Set(); }
            first.Expect("F\n"u8);
            Tests.Closed(first);

            // Coalesced data and FIN with no intervening epoll_wait.
            using var both = new CountdownEvent(2);
            using var resume = new ManualResetEventSlim();
            for (int i = 0; i < 2; i++)
                server.ScheduleAt(0, () => { both.Signal(); Check(resume.Wait(5000)); }, i);
            try
            {
                Check(both.Wait(3000));
                other.Send("Q\n"u8);
                Native.Check(Native.shutdown(other.Fd, 1));
            }
            finally { resume.Set(); }
            other.Expect("Q\n"u8);
            Tests.Closed(other);

            using var slow = new Peer(server.Port);
            slow.Expect("hi"u8);
            for (int j = 0; j < 12; j++) slow.Send("B\n"u8);
            Check(SpinWait.SpinUntil(() => server.Stats.WrittenBytes > Body.Length, 5000));
            for (int j = 0; j < 32; j++)
            {
                using var p = new Peer(server.Port);
                p.Expect("hi"u8);
                p.Send("T"u8);
                p.Send("\nZ\n"u8);
                p.Expect("tickZ\n"u8);
            }
            Check(server.Stats.WrittenBytes < 12L * Body.Length);
            for (int j = 0; j < 12; j++) slow.Expect(Body);

            for (int i = 0; i < 32; i++)
            {
                using var fired = new ManualResetEventSlim();
                long due = Stopwatch.GetTimestamp() + Stopwatch.Frequency / 1000;
                server.ScheduleAt(due, () => { Check(Stopwatch.GetTimestamp() >= due); fired.Set(); }, i % 2);
                Check(fired.Wait(2000));
            }
            Check(server.Failure == null && server.Stats.Faults == 0);
            Console.WriteLine($"Poll trial {trial} passed ownership, timers, worker stalls, backpressure and FIN");
        }
    }

    static void CheckPrefix()
    {
        // A full input buffer cannot prove a drain. Leave more than one
        // turn's frames queued without another edge, then split a frame.
        using var server = Server.StartProtocol(() => new Session(), new Options {
            Workers = 4, MaxConnections = 4, PollTrial = "short-prefix", FinishReadyBatch = true,
            ConnectionTimers = TimerIndex.HierarchicalWheel, MaxInputBytes = 2 });
        using var peer = new Peer(server.Port);
        peer.Expect("hi"u8);
        byte[] burst = new byte[2 * 70];
        for (int i = 0; i < burst.Length; i += 2) "A\n"u8.CopyTo(burst.AsSpan(i));
        peer.Send(burst);
        peer.Expect(burst);
        long read = server.Stats.ReadBytes;
        peer.Send("B"u8);
        Check(SpinWait.SpinUntil(() => server.Stats.ReadBytes == read + 1, 3000));
        peer.Send("\nQ\n"u8);
        Native.Check(Native.shutdown(peer.Fd, 1));
        peer.Expect(Body);
        peer.Expect("Q\n"u8);
        Tests.Closed(peer);
        Check(server.Failure == null && server.Stats.Faults == 0);
    }
}
#endif
