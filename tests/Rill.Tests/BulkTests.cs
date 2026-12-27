using Lab;
using Rill;
using Rill.Samples;

static class BulkTests
{
    static void Check(bool ok)
    {
        if (!ok) throw new IOException("Incremental bulk parser failed");
    }

    // Present exactly the bytes available at each cut. TCP could combine separate sends.
    static void Fragmented(int cuts)
    {
        var wire = "$5\r\na\nb\nc\r\n"u8;
        var slot = new Connection(-1, 0) { Generation = 1 };
        var state = new BulkState();
        var timers = new Timers();
        var context = new ConnectionContext(ref slot, 1, timers, 10, reading: true);
        BulkProtocol.OnOpen(ref context, ref state);
        long deadline = timers.Next;
        Check(deadline != long.MaxValue);
        for (int end = 1; end <= wire.Length; end++)
        {
            if (end < wire.Length && (cuts & (1 << (end - 1))) == 0) continue;
            slot.End = end;
            while (slot.Start < end)
            {
                int before = slot.Start;
                BulkProtocol.OnRead(ref context, ref state, wire[before..end]);
                Check(!slot.Closing && !slot.Yielding && !slot.Paused);
                if (before == slot.Start) break;
            }
            if (end < wire.Length) Check(slot.Pending.IsEmpty && timers.Next == deadline);
            if (end < 4) Check(state.Phase == Phase.Header && slot.Start == 0);
            else if (end < 9) Check(state.Phase == Phase.Payload && slot.Start == end && state.Remaining == 9 - end);
            else if (end < 11) Check(state.Phase == Phase.Trailer && slot.Start == 9 && state.LineFeeds == 2);
            else Check(state.Phase == Phase.Header && slot.Start == end && slot.Pending.Span.SequenceEqual(":2\r\n"u8));
        }
    }

    // Make the frame deadline due without sleeping. A partial field must not
    // replace the deadline, even after consuming several chunks of the body.
    static void Deadline(int end)
    {
        var wire = "$5\r\na\nb\nc\r\n"u8;
        var slot = new Connection(-1, 0) { Generation = 1 };
        var timers = new Timers();
        var state = new BulkState();
        var c = new ConnectionContext(ref slot, 1, timers, 10, reading: true);
        BulkProtocol.OnOpen(ref c, ref state);
        c.ScheduleAt(1, 1);
        for (int i = 1; i <= end; i++)
        {
            slot.End = i;
            BulkProtocol.OnRead(ref c, ref state, wire[slot.Start..i]);
        }
        timers.TakeDue(1, out long tag);
        if (end == wire.Length)
        {
            Check(tag == 0 && timers.Next is > 1 and < long.MaxValue && !slot.Pending.IsEmpty);
            return;
        }
        Check(tag == c.Id && slot.Pending.IsEmpty);
        Check(timers.TryClaim(ref slot.TimerHead, out int timerId) && timerId == 1);
        BulkProtocol.OnTimer(ref c, ref state, timerId);
        Check(slot.Closing && slot.Pending.IsEmpty);
    }

    // Force actual TCP reads on alternating connections. A single worker has
    // to leave each partial frame before it can read from the other socket.
    static void Interleaved(Scheduling policy)
    {
        using var server = new Server<BulkProtocol, BulkState>(new Options
        {
            Workers = 1, Policy = policy, MaxInputBytes = 32, MaxResponseBytes = 10
        });
        using var first = new Peer(server.Port);
        using var second = new Peer(server.Port);
        long sent = 0;
        void Deliver(Peer peer, ReadOnlySpan<byte> bytes)
        {
            peer.Send(bytes);
            sent += bytes.Length;
            Check(SpinWait.SpinUntil(() => server.Stats.ReadBytes == sent, 5000));
        }

        Deliver(first, "$5\r"u8);
        Deliver(second, "$0\r"u8);
        Deliver(first, "\na\n"u8);      // Two of five payload bytes.
        Deliver(second, "\n\r"u8);     // Empty frame, partial trailer.
        Deliver(first, "b\nc\r"u8);    // Both connections now hold a CR.
        Deliver(second, "\n$3\r\nxyz\r\n"u8);
        second.Expect(":0\r\n:0\r\n"u8);
        Deliver(first, "\n$1\r\n\n\r\n"u8);
        first.Expect(":2\r\n:1\r\n"u8);
        Check(server.Failure == null && server.Stats.Faults == 0);
    }

    internal static void Run()
    {
        // Every partition of an eleven-byte frame, including byte-at-a-time delivery.
        for (int cuts = 0; cuts < 1 << 10; cuts++) Fragmented(cuts);
        for (int end = 0; end <= 11; end++) Deadline(end);
        foreach (var policy in Enum.GetValues<Scheduling>()) Interleaved(policy);

        using var server = new Server<BulkProtocol, BulkState>(new Options
        {
            Workers = 1, MaxInputBytes = 32, MaxResponseBytes = 10
        });
        using (var peer = new Peer(server.Port))
        {
            peer.Send("$1048576\r\n"u8);
            var chunk = new byte[8192];
            chunk.AsSpan().Fill((byte)'\n');
            for (int i = 0; i < 128; i++) peer.Send(chunk);
            peer.Send("\r\n$0\r\n\r\n$5\r\n\0\r\n$\n\r\n"u8);
            peer.Expect(":1048576\r\n:0\r\n:2\r\n"u8);
        }
        foreach (var malformed in new[] { "!1\r\n", "$\r\n", "$+1\r\n", "$-1\r\n", "$1x\r\n",
            "$1048577\r\n", "$123456789", "$1\r\naX", "$1\r\na\rX" })
        {
            using var peer = new Peer(server.Port);
            peer.Send(System.Text.Encoding.ASCII.GetBytes(malformed));
            Tests.Closed(peer);
        }
        foreach (var partial in new[] { "$12\r", "$12\r\nabc", "$1\r\na\r" })
        {
            using var peer = new Peer(server.Port);
            peer.Send(System.Text.Encoding.ASCII.GetBytes(partial));
            Native.Check(Native.shutdown(peer.Fd, 1));
            Tests.Closed(peer);
        }
        Check(server.Failure == null && server.Stats.Faults == 0);
        Console.WriteLine("Bulk parser passed all 1024 partitions, interleaved streams, frame deadlines, 1 MiB on a 32-byte buffer, pipelining, truncated and bad frames");
    }
}
