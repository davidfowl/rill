using System.ComponentModel;
using System.Runtime.InteropServices;
using Lab;
using Rill;
using static Rill.RingMemory;

static class BatchTests
{
    static void Reject<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new Exception($"Expected {typeof(T).Name}");
    }

    internal static void Run()
    {
        Wraparound();
        PartialSubmissions();
        Reject<ArgumentException>(() => Options.Validate(new() { BatchRingReceives = true }));
        Reject<ArgumentException>(() => Options.Validate(new() { UseIoUring = true, BatchRingReceives = true, Policy = Scheduling.Steal }));
        // io_uring_params embeds three reserved words. Verify that the
        // managed field aliases the same bytes passed to the kernel.
        Parameters parameters = default;
        Span<uint> reserved = parameters.Reserved;
        var layout = MemoryMarshal.AsBytes(new Span<Parameters>(ref parameters));
        reserved[2] = uint.MaxValue;
        if (reserved.Length != 3 || layout.Length != 120 || Marshal.SizeOf<Parameters>() != 120 ||
            Marshal.OffsetOf<Parameters>(nameof(Parameters.Reserved)) != 28 ||
            Marshal.OffsetOf<Parameters>(nameof(Parameters.Sq)) != 40 ||
            Marshal.OffsetOf<Parameters>(nameof(Parameters.Cq)) != 80 ||
            MemoryMarshal.Read<uint>(layout[36..]) != uint.MaxValue)
            throw new Exception("Unexpected io_uring_params layout");

        // The io_uring ABI uses byte offsets. A bad offset must fail
        // inside the borrowed range, even without a live Linux ring.
        var bytes = new byte[8];
        Word(bytes, 4) = 17;
        if (Volatile.Read(ref Word(bytes, 4)) != 17 || bytes[4] != 17)
            throw new Exception("Mapped word was copied");
        Reject<ArgumentOutOfRangeException>(() => Word(bytes, 8));
        Reject<OverflowException>(() => Word(bytes, uint.MaxValue));
        Reject<ArgumentOutOfRangeException>(() => Completions(bytes, new Offsets { B = 16 }));
        Reject<ArgumentOutOfRangeException>(() => Indices(bytes, new Offsets { ArrayOrFlags = 12 }));

        const ulong tag = 0xAABBCCDD00000000;
        var results = new int[64];
        ulong seen = 0;
        for (int i = 63; i >= 0; i--)
            RingBatch.Accept(new Completion { Id = tag | (uint)i, Result = i - 11 }, tag, results, ref seen);
        if (seen != ulong.MaxValue || results.Where((n, i) => n != i - 11).Any())
            throw new Exception("Reordered ring completions");
        Reject<IOException>(() => RingBatch.Accept(new Completion { Id = tag | 63 }, tag, results, ref seen));
        seen = 0;
        Reject<IOException>(() => RingBatch.Accept(new Completion { Id = tag - 1 }, tag, results, ref seen));
        Reject<IOException>(() => RingBatch.Accept(new Completion { Id = tag | 64 }, tag, results, ref seen));
        Reject<IOException>(() => RingBatch.Accept(new Completion { Id = tag, Flags = 2 }, tag, results, ref seen));
        if (seen != 0 || RingBatch.Progress(-11, 18) != 0 || RingBatch.Progress(-4, 18) != 0)
            throw new Exception("Invalid completion consumed data");
        foreach (int size in new[] { 18, 22 })
        {
            for (int i = 1; i <= size; i++)
                if (RingBatch.Progress(i, size) != i) throw new Exception("Short operation");
            Reject<EndOfStreamException>(() => RingBatch.Progress(0, size));
            Reject<Win32Exception>(() => RingBatch.Progress(-32, size));
            Reject<IOException>(() => RingBatch.Progress(size + 1, size));
        }
        if (!OperatingSystem.IsLinux()) return;
        Exercise("staged");
        if (Environment.GetEnvironmentVariable("RILL_TEST_RING") != "1") return;
        if (System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture ==
            System.Runtime.InteropServices.Architecture.X64)
        {
            var mapping = new RingMemory(64);
            mapping.Dispose();
            Reject<ObjectDisposedException>(() => _ = mapping.Sq.Length);
            Reject<ObjectDisposedException>(() => _ = mapping.Cq.Length);
            Reject<ObjectDisposedException>(() => _ = mapping.Slots.Length);
            using var pool = new CompletionPool(64);
            using var poller = new UringPoll(pool, 64);
            poller.Wake();
            if (poller.Wait(new long[1], 1_000_000, []) != 0) throw new Exception("Spurious ring event");
        }
        Exercise("send");
        Exercise("duplex");
        TestReadAhead();
    }

    static void Wraparound()
    {
        const int RingBytes = 128, Capacity = 2;
        Span<byte> ring = stackalloc byte[RingBytes];
        Span<Submission> slots = stackalloc Submission[Capacity];
        ring.Clear();
        var offsets = new Offsets { Head = 0, Tail = 4, ArrayOrFlags = 32, B = 48 };
        var indices = Indices(ring, offsets);
        for (int i = 0; i < Capacity; i++) indices[i] = (uint)i;
        // Exercise both the physical ring wrap and the unsigned counter wrap.
        Word(ring, offsets.Head) = Word(ring, offsets.Tail) = uint.MaxValue - 1;
        for (int i = 0; i < 3 * Capacity; i++)
        {
            ulong key = 0xabc1234500000000UL | (uint)i;
            var request = new Submission { Opcode = 6, Fd = 42, OperationFlags = 4, Id = key };
            uint head = PollRing.Publish(ring, in offsets, slots, in request);
            int index = i % Capacity;
            var entry = slots[(int)indices[index]];
            if (entry.Id != key || entry.Fd != 42 || entry.Opcode != 6 || entry.OperationFlags != 4 ||
                Word(ring, offsets.Tail) != unchecked(head + 1)) throw new Exception("Bad SQ entry");
            var entries = Completions(ring, offsets);
            entries[index] = new Completion { Id = key, Result = 1 };
            if (PollRing.Read(entries, head, Capacity).Id != key) throw new Exception("Bad CQ entry");
            Word(ring, offsets.Head) = unchecked(head + 1);
        }
        Console.WriteLine("Synthetic io_uring queue wraparound passed.");
    }

    sealed class PartialIssuer(byte[] sq, (int advance, int status)[] steps) : IReceiveIssuer
    {
        internal readonly List<ulong> Rejected = [];
        internal int Calls;
        public long SubmitReads(uint count, out int error)
        {
            ref uint head = ref Word(sq, 0);
            if (unchecked(Word(sq, 4) - head) != count || count == 0)
                throw new Exception("Resubmitted a consumed prefix");
            var (advance, status) = steps[Calls++];
            head = unchecked(head + (uint)advance);
            error = status < 0 ? -status : 0;
            return Math.Max(status, -1);
        }
        public void RejectRead(ulong token) => Rejected.Add(token);
    }

    static void PartialSubmissions()
    {
        const uint Start = uint.MaxValue - 1;
        const int Capacity = 4;
        var offsets = new Offsets { Head = 0, Tail = 4 };
        void Exercise((int advance, int status)[] steps, params ulong[] rejected)
        {
            var sq = new byte[8];
            Word(sq, 0) = Word(sq, 4) = Start;
            var slots = new Submission[Capacity];
            var batch = new ReceiveBatch();
            for (ulong id = 1; id <= Capacity; id++) batch.Stage(Start, slots, new Submission { Id = id });
            Reject<IOException>(() => batch.Stage(Start, slots, default));
            if (Word(sq, 4) != Start) throw new Exception("Published before flush");
            var script = new PartialIssuer(sq, steps);
            void Flush() => batch.Flush(script, sq, offsets, slots);
            if (rejected.Length == 0) Flush();
            else if (steps[^1].status == 0) Reject<IOException>(Flush);
            else Reject<Win32Exception>(Flush);
            Flush();
            if (script.Calls != steps.Length || batch.Count != 0 || !script.Rejected.SequenceEqual(rejected) ||
                Word(sq, 4) != Word(sq, 0)) throw new Exception("Lost a submission or released a consumed target");
        }
        Exercise([(4, 4)]);
        Exercise([(0, -4), (1, 1), (1, -4), (2, -4)]);
        Exercise([(1, 1), (1, -5)], 3, 4);
        Exercise([(3, 3), (0, 0)], 4);
        Exercise([(0, -5)], 1, 2, 3, 4);
    }

    // Preload a known prefix, then withhold the suffix until Flush returns.
    // A blocking ring receive would wait forever for the final marker.
    sealed class SplitReply(int length) : ISession
    {
        static readonly byte[] ReplyBytes = [0x82,16, 0,0,0,0,0,0,0,1, 0,0,0,0,0,0,0,9];
        int stage;
        public Reply Receive(ReadOnlySpan<byte> input)
        {
            if (input.Length < (stage == 1 ? 22 : 1)) return Reply.More;
            return stage++ switch
            {
                0 when input[0] == 1 => new(1, ReplyBytes.AsMemory(0, length)),
                1 when input[0] == 0x82 => new(22, default),
                2 when input[0] == 2 => new(1, ReplyBytes.AsMemory(length)),
                _ => throw new IOException("Unexpected frame in split response test")
            };
        }
    }

    static void TestReadAhead()
    {
        const int PeekWaitAll = 2 | 0x100;
        using var batch = new RingBatch(1, "duplex");
        Span<byte> bytes = stackalloc byte[18];
        for (int length = 0; length <= bytes.Length; length++)
        {
            int prefix = length;
            using var server = new Server(() => new SplitReply(prefix), new() { Workers = 1 });
            using var peer = new Peer(server.Port);
            peer.Send([1]);
            if (prefix > 0 && Native.Read(peer.Fd, bytes[..prefix], PeekWaitAll) != prefix)
                throw new IOException("Missing test prefix");
            batch.Stage(peer, 9, [7, 3, 1, 0]);
            batch.Flush();
            peer.Send([2]);
            batch.Verify(peer);
            batch.Reset();
        }
        Console.WriteLine("Verified ring receives with 0 through 18 bytes already queued");
    }

    static void Exercise(string driver)
    {
        using var server = new Server(() => new Realtime(), new() { Workers = 1 });
        using var batch = new RingBatch(32, driver);
        var peers = new List<Peer>();
        try
        {
            for (int i = 0; i < 32; i++)
            {
                var peer = new Peer(server.Port);
                peers.Add(peer);
                peer.Upgrade();
            }
            foreach (int count in new[] { 1, 32, 7, 31, 32, 3 })
            {
                for (int i = 0; i < count; i++) batch.Stage(peers[i], i - count, [5, 8, 11, 19]);
                batch.Flush();
                Reject<IOException>(() => batch.Verify(peers[1]));
                for (int i = 0; i < count; i++) batch.Verify(peers[i]);
                batch.Reset();
            }
        }
        finally { foreach (var peer in peers) peer.Dispose(); }
        Console.WriteLine($"Verified {driver} WebSocket groups through 32 sockets");
    }
}
