using System.Buffers;
using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Lab;
using Rill;

static class InlineTests
{
    struct Data
    {
        public long Id;
        public int Sequence;
        public byte[] Buffer;
        public Data() => throw new InvalidOperationException("Slots must use default(TState)");
    }

    // Exercise the public native-handle escape from outside the transport.
    [DllImport("libc", EntryPoint = "getsockopt", SetLastError = true)]
    static extern int UnixOption(int fd, int level, int option, ref int value, ref int size);
    [DllImport("ws2_32.dll", EntryPoint = "getsockopt", SetLastError = true)]
    static extern int WindowsOption(nint fd, int level, int option, ref int value, ref int size);

    static int closed, reportedOption;
    static Exception? probeError;
    static void Require(bool value)
    {
        if (!value) throw new InvalidOperationException("Inline protocol invariant");
    }

    readonly struct Probe : IProtocol<Data>
    {
        public static void OnOpen(ref ConnectionContext c, ref Data state)
        {
            Require(state.Id == 0 && state.Sequence == 0 && state.Buffer == null);
            state.Id = c.Id;
            nint fd = c.DangerousGetSocketHandle();
            // TCP_NODELAY (IPPROTO_TCP = 6) is set by Rill on every accepted stream.
            // Winsock may return a short boolean. Zero the whole destination
            // before the call so bytes outside the result cannot make it true.
            int size = sizeof(int), value = 0;
            bool win = OperatingSystem.IsWindows();
            int result = win
                ? WindowsOption(fd, 6, 1, ref value, ref size)
                : UnixOption((int)fd, 6, 1, ref value, ref size);
            int error = Marshal.GetLastPInvokeError();
            if (result != 0 || value == 0 || !(size == sizeof(int) || (win && size is 1 or 2)))
            {
                var ex = new InvalidOperationException(
                    $"getsockopt TCP_NODELAY returned {result}, error {error}, size {size}, value {value}");
                Interlocked.CompareExchange(ref probeError, ex, null);
                throw ex;
            }
            if (Interlocked.Exchange(ref reportedOption, 1) == 0)
                Console.WriteLine($"Native TCP_NODELAY returned {size} bytes, value {value}");
            state.Buffer = new byte[4];
            c.ScheduleAfter(TimeSpan.FromMinutes(1), 0);
            c.Write("ready"u8.ToArray());
        }

        public static void OnRead(ref ConnectionContext c, ref Data state, ReadOnlySpan<byte> input)
        {
            Require(c.Id == state.Id);
            if (input.Length < 4) return;
            Require(BinaryPrimitives.ReadInt32BigEndian(input) == ++state.Sequence);
            c.Consume(4);
            c.PauseReads();
            c.ScheduleAt(0, 1);
            c.Yield();
        }

        public static void OnTimer(ref ConnectionContext c, ref Data state, int timerId)
        {
            Require(timerId == 1 && c.Id == state.Id && c.ReadsPaused && c.CanWrite);
            BinaryPrimitives.WriteInt32BigEndian(state.Buffer, state.Sequence);
            c.Write(state.Buffer);
        }

        public static void OnWritable(ref ConnectionContext c, ref Data state)
        {
            Require(c.CanWrite && c.Id == state.Id);
            if (state.Sequence == 4) c.Close();
            else c.ResumeReads();
        }

        public static void OnClose(ref ConnectionContext c, ref Data state)
        {
            Require(c.Id == state.Id && !c.CancelTimer(0) && state.Sequence == 4);
            Interlocked.Increment(ref closed);
        }
    }

    readonly struct FaultProbe : IProtocol<Data>
    {
        public static void OnRead(ref ConnectionContext c, ref Data state, ReadOnlySpan<byte> input)
        {
            Require(state.Id == 42 && state.Sequence == 0 && state.Buffer == null);
            state.Buffer = input[..1].ToArray();
            state.Sequence++;
            if (input[0] == (byte)'!') throw new ApplicationException("Read failed");
            c.Consume(1);
            c.Write(state.Buffer);
            c.Close();
        }

        public static void OnClose(ref ConnectionContext c, ref Data state)
        {
            if (state.Buffer?[0] == (byte)'!') throw new ApplicationException("Cleanup failed");
        }
    }

    static void TestFaults()
    {
        int attempts = 0;
        using var server = new Server<FaultProbe, Data>(new Options { Workers = 1, MaxConnections = 1 },
            createState: () =>
            {
                if (++attempts == 1) throw new ApplicationException("Admission failed");
                Data seed = default;
                seed.Id = 42;
                return seed;
            });
        using (var peer = new Peer(server.Port))
        {
            Require(SpinWait.SpinUntil(() => server.Stats is { Accepted: 0, Active: 0, Faults: 1 }, 5000));
        }
        using (var peer = new Peer(server.Port))
        {
            peer.Send("!"u8);
            Require(SpinWait.SpinUntil(() => server.Stats is { Active: 0, Faults: 3 }, 5000));
        }
        using (var peer = new Peer(server.Port))
        {
            peer.Send("x"u8);
            peer.Expect("x"u8);
            Require(SpinWait.SpinUntil(() => server.Stats.Active == 0, 5000));
        }
        Require(server.Stats is { Accepted: 2, Faults: 3 } && server.Failure == null);
    }

    static void TestScratch()
    {
        var c = new Connection(-1, 0);
        var other = new Connection(-1, 0);
        byte[]? first = null, second = null;
        try
        {
            // A complete request leaves the array on its worker.
            "abcd"u8.CopyTo(c.Tail(4, ref first));
            c.Start = c.End = 4;
            c.FinishInput(ref first);
            Require(first != null && c.Input == null && c.Start == 0 && c.End == 0);

            // A partial header needs compaction, then a handoff to the slot.
            var original = first;
            "ab$5"u8.CopyTo(c.Tail(4, ref first));
            c.Start = 2;
            c.End = 4;
            var rest = c.Tail(4, ref first);
            Require(rest.Length == 2 && c.Start == 0 && c.End == 2 && first == original);
            rest[0] = (byte)'\r';
            c.End++;
            c.FinishInput(ref first);
            Require(first == null && c.Input == original);

            // The first worker services another socket. The second has a
            // scratch array of its own and steals the incomplete request.
            other.Tail(4, ref first).Fill(42);
            other.FinishInput(ref first);
            other.Tail(4, ref second).Fill(7);
            other.FinishInput(ref second);
            Require(first != null && second != null && first != second && c.Input != first && c.Input != second);
            var spare = second;
            c.Tail(4, ref second)[0] = (byte)'\n';
            c.End++;
            Require(c.Input.AsSpan(0, 4).SequenceEqual("$5\r\n"u8) && c.Tail(4, ref second).IsEmpty);
            c.Start = c.End;
            c.FinishInput(ref second);
            Require(c.Input == null && second == spare);

            // Force growth from worker storage, then from slot storage.
            int size = first!.Length;
            int limit = 3 * size;
            c.Tail(limit, ref first).Fill(11);
            c.End = size;
            var tail = c.Tail(limit, ref first);
            Require(tail.Length == size && first == null && c.Input != null);
            tail.Fill(12);
            c.End += tail.Length;
            c.FinishInput(ref first);
            tail = c.Tail(limit, ref second);
            Require(tail.Length == size && second == spare);
            Require(c.Input.AsSpan(0, size).IndexOfAnyExcept((byte)11) == -1);
            Require(c.Input.AsSpan(size, size).IndexOfAnyExcept((byte)12) == -1);
            c.End = limit;
            Require(c.Tail(limit, ref second).IsEmpty);
        }
        finally
        {
            c.Release();
            if (first != null) ArrayPool<byte>.Shared.Return(first);
            if (second != null) ArrayPool<byte>.Shared.Return(second);
        }
    }

    public static void Run()
    {
        TestScratch();
        TestFaults();
        Span<byte> messages = stackalloc byte[16];
        for (int i = 0; i < 4; i++) BinaryPrimitives.WriteInt32BigEndian(messages[(4 * i)..], i + 1);
        foreach (var policy in Enum.GetValues<Scheduling>())
        {
            using var server = new Server<Probe, Data>(new Options { Workers = 2, Policy = policy, MaxConnections = 80 });
            for (int pass = 0; pass < 2; pass++)
            {
                int start = closed;
                var peers = new List<Peer>();
                try
                {
                    // Cross a page boundary, release all slots, then force reuse.
                    for (int i = 0; i < 80; i++) peers.Add(new Peer(server.Port));
                    foreach (var p in peers) { p.Expect("ready"u8); p.Send(messages[..2]); }
                    foreach (var p in peers) p.Send(messages[2..]);
                    foreach (var p in peers) p.Expect(messages);
                    Require(SpinWait.SpinUntil(() => Volatile.Read(ref closed) == start + peers.Count &&
                        server.Stats.Active == 0, 5000));
                    Require(server.Failure == null && server.Stats.Faults == 0);
                }
                catch (Exception ex)
                {
                    throw new InvalidOperationException(
                        $"Inline protocol {policy}, pass {pass}, {server.Stats}", probeError ?? server.Failure ?? ex);
                }
                finally { foreach (var p in peers) p.Dispose(); }
            }
        }
        Console.WriteLine("Inline state, callback failures, native TCP_NODELAY, fragmented frames, timers, pause, yield and slot reuse passed");
    }
}
