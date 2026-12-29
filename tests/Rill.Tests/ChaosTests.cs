using System.Buffers.Binary;
using System.Diagnostics;
using Rill;

// Randomized clients against one poller at a time. The server runs in a child
// process so a wrapper such as strace can inject faults into its system calls
// alone. Every reply is checked byte for byte and the run ends with a ledger:
// no fatal error, exact fault count, every open matched by a close, no live
// connection, no outstanding operation and no leaked descriptor.
//   chaos <backend,policy,workers,timers> <seconds> <seed> [clients]
//   chaos-serve <backend,policy,workers,timers>
// CHAOS_WRAP holds an optional command prefix for the server process.
internal static class ChaosTests
{
    const int MaxFrame = 4096, MaxBig = 2 * 1024 * 1024;
    const byte Echo = 0, Big = 1, Timer = 2, CloseAfter = 3, AbortNow = 4, Pause = 5, Throw = 6;
    static readonly byte[] TimerReply = [1, 0, Timer];
    static long opens, closes, closedUnopened, timerRetries;

    sealed class ChaosException : Exception;

    struct State
    {
        public byte[]? Buffer;
        public int BigRemaining, BigPosition;
        public byte BigSeed;
        public bool Opened;
    }

    readonly struct Protocol : IProtocol<State>
    {
        public static void OnOpen(ref ConnectionContext c, ref State state)
        {
            state.Opened = true;
            Interlocked.Increment(ref opens);
        }

        public static void OnRead(ref ConnectionContext c, ref State state, ReadOnlySpan<byte> input)
        {
            if (input.Length < 2) return;
            int length = BinaryPrimitives.ReadUInt16LittleEndian(input);
            if (length == 0 || length > MaxFrame) { c.Abort(); return; }
            if (input.Length < 2 + length) return;
            if (!c.CanWrite) throw new InvalidOperationException("OnRead ran with output pending");
            var buffer = state.Buffer ??= new byte[2 + MaxFrame];
            switch (input[2])
            {
                case Echo or CloseAfter:
                    input[..(2 + length)].CopyTo(buffer);
                    bool close = input[2] == CloseAfter;
                    c.Consume(2 + length);
                    c.Write(buffer, 0, 2 + length);
                    if (close) c.Close();
                    break;
                case Big:
                    state.BigRemaining = BinaryPrimitives.ReadInt32LittleEndian(input[3..]);
                    state.BigSeed = input[7];
                    state.BigPosition = 0;
                    if (state.BigRemaining is < 1 or > MaxBig) { c.Abort(); return; }
                    c.Consume(2 + length);
                    WriteBig(ref c, ref state);
                    break;
                case Timer:
                    int delay = input[3];
                    c.Consume(2 + length);
                    c.ScheduleAfter(TimeSpan.FromMilliseconds(delay), 1);
                    break;
                case Pause:
                    int pause = input[3];
                    c.Consume(2 + length);
                    c.PauseReads();
                    c.ScheduleAfter(TimeSpan.FromMilliseconds(pause), 2);
                    break;
                case AbortNow:
                    c.Consume(2 + length);
                    c.Abort();
                    break;
                case Throw:
                    throw new ChaosException();
                default:
                    c.Abort();
                    break;
            }
        }

        static void WriteBig(ref ConnectionContext c, ref State state)
        {
            var buffer = state.Buffer!;
            int n = Math.Min(state.BigRemaining, buffer.Length);
            for (int i = 0; i < n; i++) buffer[i] = Pattern(state.BigSeed, state.BigPosition + i);
            state.BigRemaining -= n;
            state.BigPosition += n;
            c.Write(buffer, 0, n);
        }

        public static void OnWritable(ref ConnectionContext c, ref State state)
        {
            if (state.BigRemaining > 0) WriteBig(ref c, ref state);
        }

        public static void OnTimer(ref ConnectionContext c, ref State state, int id)
        {
            if (id == 2) { c.ResumeReads(); return; }
            if (c.CanWrite) { c.Write(TimerReply); return; }
            Interlocked.Increment(ref timerRetries);
            c.ScheduleAfter(TimeSpan.FromMilliseconds(1), 1);
        }

        public static void OnClose(ref ConnectionContext c, ref State state)
        {
            if (state.Opened) Interlocked.Increment(ref closes); else Interlocked.Increment(ref closedUnopened);
            state = default;
        }
    }

    static byte Pattern(byte seed, int position) => (byte)(position * 31 + seed + (position >> 8));

    static Options Parse(string spec)
    {
        if (spec.Split(',') is not [var backend, var policy, var workers, var timers])
            throw new ArgumentException("Expected backend,policy,workers,timers");
        var options = new Options
        {
            Policy = Enum.Parse<Scheduling>(policy), Workers = int.Parse(workers),
            ConnectionTimers = Enum.Parse<TimerIndex>(timers), MaxConnections = 1024,
            MaxInputBytes = 2 * (MaxFrame + 2), Quantum = 4096, CaptureFaults = true,
            KeepAliveSeconds = int.Parse(Environment.GetEnvironmentVariable("CHAOS_KEEPALIVE") ?? "0")
        };
        return backend switch
        {
            "poll" => options, // the platform default: epoll, kqueue or WSAPoll
            "epoll-level" => options with { BalancedPoll = EpollMode.Level },
            "epoll-edge" => options with { BalancedPoll = EpollMode.Edge },
            "epoll-oneshot" => options with { BalancedPoll = EpollMode.OneShot },
            "uring" => options with { UseIoUring = true },
            "uring-batch" => options with { UseIoUring = true, BatchRingReceives = true },
            "iocp" => options with { UseIocp = true },
            "iocp-zero" => options with { UseIocp = true, IocpZeroByteReads = true },
            "iocp-posted" => options with { UseIocp = true, PostOnlyIocp = true },
            "rio" => options with { UseRio = true },
            "rio-512" => options with { UseRio = true, RioReceiveBytes = 512, RioBulkSendBytes = 65536, RioWarmSends = 64 },
            _ => throw new ArgumentException("Unknown backend " + backend)
        };
    }

    // Count what a server could leak. The runtime opens descriptors of its
    // own after startup, so on Linux count sockets and event objects by kind.
    static int Descriptors()
    {
        if (OperatingSystem.IsLinux())
        {
            int count = 0;
            foreach (string path in Directory.GetFiles("/proc/self/fd"))
            {
                string? target = null;
                try { target = File.ResolveLinkTarget(path, false)?.Name; } catch (IOException) { }
                if (Environment.GetEnvironmentVariable("CHAOS_FDS") == "1") Console.Error.WriteLine("FD " + target);
                if (target != null && (target.StartsWith("socket:") || target.Contains("eventpoll") ||
                    target.Contains("eventfd") || target.Contains("io_uring"))) count++;
            }
            return count;
        }
        if (OperatingSystem.IsMacOS()) return Directory.GetFiles("/dev/fd").Length;
        using var self = Process.GetCurrentProcess();
        return self.HandleCount;
    }

    internal static void Serve(string spec)
    {
        var options = Parse(spec);
        int before = Descriptors();
        var server = new Server<Protocol, State>(options);
        Console.WriteLine(server.Port);
        // Name any isolated exception other than the deliberate one.
        int reported = 0;
        var watcher = new Thread(() =>
        {
            while (true)
            {
                if (server.TakeFault() is { } fault && fault.Exception is not ChaosException && Interlocked.Increment(ref reported) <= 5)
                    Console.Error.WriteLine($"UNEXPECTED FAULT {fault.Source}: {fault.Exception.GetType().Name}: {fault.Exception.Message}");
                Thread.Sleep(1);
            }
        }) { IsBackground = true, Name = "Fault watcher" };
        watcher.Start();
        string Ledger() => string.Join(' ', server.Stats.Accepted, server.Stats.Rejected, server.Stats.Active, server.Stats.Faults,
            Interlocked.Read(ref opens), Interlocked.Read(ref closes), Interlocked.Read(ref closedUnopened),
            server.Failure == null ? "ok" : "failed:" + server.Failure.GetType().Name + ":" + server.Failure.Message.Replace(' ', '_'));
        while (Console.ReadLine() is { } command)
        {
            if (command == "stats") { Console.WriteLine(Ledger()); continue; }
            if (command == "dump")
            {
                // Group identical states so a few lines describe hundreds of stuck connections.
                foreach (var group in server.DescribeLive(4096).Select(l => l[(l.IndexOf("kernel_peek"))..]).GroupBy(l => l).OrderByDescending(g => g.Count()).Take(12))
                    Console.Error.WriteLine($"STUCK x{group.Count()} {group.Key}");
                Console.WriteLine("dumped");
                continue;
            }
            if (command != "stop") break;
            if (server.Failure is { } fatal) Console.Error.WriteLine("SERVER FAILURE " + fatal);
            server.Dispose();
            int outstanding = 0;
            for (int i = 0; i < options.Workers; i++) outstanding += server.GetWorkerStatistics(i).OutstandingIo ?? 0;
            // Deferred closes and runtime helpers settle shortly after disposal.
            int after = Descriptors();
            for (int i = 0; i < 50 && after > before; i++) { Thread.Sleep(20); after = Descriptors(); }
            Console.WriteLine($"{Ledger()} {outstanding} {before} {after} {Interlocked.Read(ref timerRetries)} {server.AcceptPauses}");
            return;
        }
        server.Dispose();
    }

    // How long does the server hold a connection whose client left while a
    // large reply was still being written? Each mode starts 32 such clients.
    //   clean  close with the rest of the reply unread
    //   reset  close with zero linger
    //   half   shut down sending, keep the socket open and never read again
    //   idle   keep the socket open and never read again (the control: must stay)
    internal static int Departures(string spec)
    {
        Parse(spec);
        var start = new ProcessStartInfo { RedirectStandardInput = true, RedirectStandardOutput = true, UseShellExecute = false };
        string host = Environment.ProcessPath!;
        string[] command = Path.GetFileNameWithoutExtension(host).Equals("dotnet", StringComparison.OrdinalIgnoreCase)
            ? [host, typeof(ChaosTests).Assembly.Location, "chaos-serve", spec] : [host, "chaos-serve", spec];
        start.FileName = command[0];
        foreach (string argument in command[1..]) start.ArgumentList.Add(argument);
        using var child = Process.Start(start)!;
        string Line() => child.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(60)).GetAwaiter().GetResult()
            ?? throw new IOException("The server process ended early");
        int port = int.Parse(Line());
        int Live()
        {
            child.StandardInput.WriteLine("stats");
            return int.Parse(Line().Split(' ')[2]);
        }
        const int Count = 32, WatchSeconds = 20;
        var random = new Random(1);
        var some = new byte[4096];
        byte[] BigRequest(int size)
        {
            var request = new byte[5];
            BinaryPrimitives.WriteInt32LittleEndian(request, size);
            return Frame(Big, request);
        }
        // situation: what the server is doing when the client leaves.
        //   writing   blocked in a write (eight pipelined 2 MiB replies, 4 KiB read)
        //   replied   finished a 30,000-byte reply the client only partly read, now waiting to read
        //   partial   waiting for the rest of a frame
        //   fresh     accepted, nothing received
        // departure: clean close, reset, half (shutdown of sending, socket kept), idle (kept, the control).
        foreach (string situation in new[] { "writing", "replied", "partial", "fresh" })
            foreach (string mode in new[] { "clean", "reset", "half", "idle" })
            {
                var held = new List<nint>();
                for (int i = 0; i < Count; i++)
                {
                    nint fd = Native.Connect(port);
                    switch (situation)
                    {
                        case "writing":
                            for (int k = 0; k < 8; k++) Send(fd, random, BigRequest(MaxBig), Fragments.Whole);
                            ReadExact(fd, some);
                            break;
                        case "replied":
                            Send(fd, random, BigRequest(30000), Fragments.Whole);
                            ReadExact(fd, some.AsSpan(0, 100));
                            break;
                        case "partial":
                            Send(fd, random, Frame(Echo, new byte[500]).AsSpan(0, 200), Fragments.Whole);
                            break;
                    }
                    if (situation != "writing") Thread.Sleep(2); // let the server reach its wait
                    if (mode == "clean") Native.Close(fd);
                    else if (mode == "reset") Native.Abort(fd);
                    else
                    {
                        if (mode == "half") Native.shutdown(fd, 1);
                        held.Add(fd);
                    }
                }
                var clock = Stopwatch.StartNew();
                int live = Live();
                var samples = new List<string>();
                double emptied = -1;
                while (clock.Elapsed.TotalSeconds < (mode == "idle" ? 3 : WatchSeconds))
                {
                    live = Live();
                    if (samples.Count == 0 || clock.Elapsed.TotalSeconds >= samples.Count * 5) samples.Add($"{clock.Elapsed.TotalSeconds:F0}s={live}");
                    if (live == 0) { emptied = clock.Elapsed.TotalSeconds; break; }
                    Thread.Sleep(100);
                }
                Console.WriteLine($"DEPART {spec} server={situation} client={mode} started={Count} live_at_end={live} emptied_s={(emptied < 0 ? "never" : emptied.ToString("F1"))} samples={string.Join(',', samples)}");
                foreach (nint fd in held) Native.Abort(fd);
                // Let held sockets go before the next case. Anything left is carried over and visible.
                for (int i = 0; i < 50 && Live() != 0; i++) Thread.Sleep(100);
            }
        // After a graceful close the server waits for the peer, but only for
        // Options.LingerMs (1 s by default).
        //   closes   the client closes as soon as it has read the reply and the end of stream
        //   silent   the client keeps its socket open and sends nothing
        //   talking  the client keeps sending
        int failures = 0;
        foreach (string mode in new[] { "closes", "silent", "talking" })
        {
            var held = new List<nint>();
            var frame = Frame(CloseAfter, new byte[40]);
            for (int i = 0; i < Count; i++)
            {
                nint fd = Native.Connect(port);
                Exchange(fd, random, frame, Fragments.Whole);
                ExpectClosed(fd, cleanOnly: true);
                if (mode == "closes") Native.Close(fd); else held.Add(fd);
            }
            var clock = Stopwatch.StartNew();
            double emptied = -1;
            var noise = new byte[512];
            while (clock.Elapsed.TotalSeconds < 6)
            {
                if (Live() == 0) { emptied = clock.Elapsed.TotalSeconds; break; }
                if (mode == "talking") foreach (nint fd in held) Native.Write(fd, noise);
                Thread.Sleep(20);
            }
            // A client that closes is released at once. One that stays is held for
            // about the linger time and no longer.
            bool ok = mode == "closes" ? emptied is >= 0 and < 0.5 : emptied is > 0.5 and < 3;
            if (!ok) failures++;
            Console.WriteLine($"LINGER {spec} client={mode} started={Count} released_s={(emptied < 0 ? "never" : emptied.ToString("F2"))} {(ok ? "ok" : "UNEXPECTED")}");
            foreach (nint fd in held) Native.Abort(fd);
        }
        child.StandardInput.WriteLine("stop");
        Line();
        child.WaitForExit(30000);
        return failures;
    }

    sealed class Tally
    {
        public long Connections, Frames, Bytes, Throws, Halves, Resets, Stalls, Drops, Walked, PortsExhausted, MidClean, MidReset, Trailing, TrailingLost, ConnectTimeouts;
        public int MaxSteps = 10;
        public string? Failure;
    }

    internal static int Run(string spec, int seconds, int seed, int clients)
    {
        Parse(spec);
        var start = new ProcessStartInfo { RedirectStandardInput = true, RedirectStandardOutput = true, UseShellExecute = false };
        string[] wrap = (Environment.GetEnvironmentVariable("CHAOS_WRAP") ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string host = Environment.ProcessPath!;
        string[] command = Path.GetFileNameWithoutExtension(host).Equals("dotnet", StringComparison.OrdinalIgnoreCase)
            ? [host, typeof(ChaosTests).Assembly.Location, "chaos-serve", spec] : [host, "chaos-serve", spec];
        string[] all = [.. wrap, .. command];
        start.FileName = all[0];
        foreach (string argument in all[1..]) start.ArgumentList.Add(argument);
        using var child = Process.Start(start)!;
        string Line() => child.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(60)).GetAwaiter().GetResult()
            ?? throw new IOException("The server process ended early");
        int port = int.Parse(Line());
        var tally = new Tally();
        bool tolerateDrops = Environment.GetEnvironmentVariable("CHAOS_EXTRA_FAULTS") == "1";
        // Windows keeps each closed client port in TIME_WAIT. Thousands of
        // short connections exhaust the dynamic range, so use fewer, longer ones there.
        long cap = long.Parse(Environment.GetEnvironmentVariable("CHAOS_CONNECTIONS") ?? (OperatingSystem.IsWindows() ? "400" : "0"));
        if (cap > 0) tally.MaxSteps = 120;
        static bool Dropped(string message) => message.Contains("end of stream") || message.Contains(" with 0") ||
            message.Contains("with 104") || message.Contains("with 54") || message.Contains("with 32") || message.Contains("with 10054");
        var clock = Stopwatch.StartNew();
        var threads = new Thread[clients];
        for (int t = 0; t < clients; t++)
        {
            int lane = t;
            threads[t] = new Thread(() =>
            {
                var random = new Random(HashCode.Combine(seed, lane));
                long connection = 0;
                try
                {
                    while (clock.Elapsed.TotalSeconds < seconds && Volatile.Read(ref tally.Failure) == null &&
                        (cap == 0 || Interlocked.Read(ref tally.Connections) < cap))
                    {
                        connection++;
                        try { Session(port, random, tally); }
                        catch (IOException ex) when (ex.Message.StartsWith("connect: ") && (ex.Message.Contains("Only one usage") || ex.Message.Contains("10048")))
                        {
                            // The client ran out of local ports. That says nothing about the server.
                            Interlocked.Increment(ref tally.PortsExhausted);
                            return;
                        }
                        catch (IOException ex) when (OperatingSystem.IsWindows() && ex.Message.StartsWith("connect: ") &&
                            ex.Message.Contains("did not properly respond") && Interlocked.Increment(ref tally.ConnectTimeouts) <= 2)
                        {
                            // Windows can ignore a SYN whose address pair matches a connection
                            // still in TIME_WAIT. The server never sees it. Allow two per run
                            // and report them. A server that stopped accepting would exceed that.
                        }
                        catch (IOException ex) when (tolerateDrops && Dropped(ex.Message))
                        {
                            // An injected kernel failure may cost the server this one connection.
                            Interlocked.Increment(ref tally.Drops);
                        }
                        catch (Exception ex)
                        {
                            Interlocked.CompareExchange(ref tally.Failure, $"lane {lane} connection {connection}: {ex.Message}", null);
                        }
                    }
                }
                catch (Exception ex) { Interlocked.CompareExchange(ref tally.Failure, ex.ToString(), null); }
            }) { Name = "Chaos " + t };
            threads[t].Start();
        }
        foreach (var thread in threads) thread.Join();

        string[] ledger = [];
        string? problem = tally.Failure;
        int drainSeconds = int.Parse(Environment.GetEnvironmentVariable("CHAOS_DRAIN_SECONDS") ?? "15");
        double drained = 0;
        try
        {
            // Every client socket is closed. The server must notice all of them.
            var wait = Stopwatch.StartNew();
            do
            {
                child.StandardInput.WriteLine("stats");
                ledger = Line().Split(' ');
                if (ledger[2] == "0" && ledger[4] == ledger[5]) break;
                Thread.Sleep(50);
            } while (wait.Elapsed.TotalSeconds < drainSeconds);
            drained = wait.Elapsed.TotalSeconds;
            if (ledger[2] != "0")
            {
                problem ??= $"{ledger[2]} connections still live {drainSeconds} s after every client closed";
                child.StandardInput.WriteLine("dump");
                Line();
            }
            if (problem == null)
            {
                // The server must still serve a fresh connection.
                nint probe = Native.Connect(port);
                try { Exchange(probe, new Random(seed), Frame(Echo, new byte[] { 1, 2, 3 }), Fragments.Whole); }
                finally { Native.Close(probe); }
            }
            child.StandardInput.WriteLine("stop");
            ledger = Line().Split(' ');
            if (!child.WaitForExit(30000)) { child.Kill(true); problem ??= "the server did not exit"; }
            else if (child.ExitCode != 0) problem ??= "the server exited with " + child.ExitCode;
        }
        catch (Exception ex)
        {
            problem ??= "ledger: " + ex.Message;
            try { child.Kill(true); } catch (InvalidOperationException) { }
        }
        if (problem == null && ledger.Length == 13)
        {
            long accepted = long.Parse(ledger[0]), rejected = long.Parse(ledger[1]), faults = long.Parse(ledger[3]);
            long opened = long.Parse(ledger[4]), closed = long.Parse(ledger[5]), unopened = long.Parse(ledger[6]);
            if (ledger[7] != "ok") problem = "server failure " + ledger[7];
            else if (ledger[2] != "0") problem = "live connections after disposal";
            // Injected kernel failures add isolated faults of their own.
            // A rejected connection also looks closed to a client that sent the throwing frame.
            else if (Environment.GetEnvironmentVariable("CHAOS_EXTRA_FAULTS") == "1" ? rejected == 0 && faults < tally.Throws : faults != tally.Throws)
                problem = $"{faults} faults for {tally.Throws} deliberate exceptions";
            else if (opened != closed) problem = $"{opened} opens and {closed} closes";
            // Accepted counts admitted connections only. Rejected ones are counted apart.
            else if (opened + unopened != accepted) problem = $"{accepted} accepted, {opened} opened, {unopened} closed unopened, {rejected} rejected";
            else if (ledger[8] != "0") problem = ledger[8] + " operations outstanding after disposal";
            // Windows handle counts and the macOS descriptor list include the runtime's own. A leak per connection would dwarf the slack.
            else if (int.Parse(ledger[10]) > int.Parse(ledger[9]) + (OperatingSystem.IsWindows() ? 64 : OperatingSystem.IsMacOS() ? 32 : 0))
                problem = $"descriptors grew from {ledger[9]} to {ledger[10]}";
        }
        else problem ??= "short ledger: " + string.Join(' ', ledger);
        Console.WriteLine($"{(problem == null ? "PASS" : "FAIL")} {spec} seed={seed} seconds={seconds} clients={clients} " +
            $"connections={tally.Connections} frames={tally.Frames} bytes={tally.Bytes} throws={tally.Throws} halves={tally.Halves} " +
            $"resets={tally.Resets} stalls={tally.Stalls} drops={tally.Drops} walked={tally.Walked} mid_clean={tally.MidClean} mid_reset={tally.MidReset} trailing={tally.Trailing} trailing_lost={tally.TrailingLost} ports_exhausted={tally.PortsExhausted} connect_timeouts={Math.Min(tally.ConnectTimeouts, 99)} drain_s={drained:F1} accept_pauses={(ledger.Length == 13 ? ledger[12] : "?")} rejected={(ledger.Length > 1 ? ledger[1] : "?")} ledger={string.Join('/', ledger)}{(problem == null ? "" : " problem=" + problem)}");
        return problem == null ? 0 : 1;
    }

    enum Fragments { Whole, Random, Bytes }

    static byte[] Frame(byte op, ReadOnlySpan<byte> payload)
    {
        var frame = new byte[3 + payload.Length];
        BinaryPrimitives.WriteUInt16LittleEndian(frame, (ushort)(1 + payload.Length));
        frame[2] = op;
        payload.CopyTo(frame.AsSpan(3));
        return frame;
    }

    static void Send(nint fd, Random random, ReadOnlySpan<byte> data, Fragments mode)
    {
        while (!data.IsEmpty)
        {
            int n = mode switch
            {
                Fragments.Whole => data.Length,
                Fragments.Bytes => 1,
                _ => random.Next(1, Math.Min(data.Length, 700) + 1)
            };
            int sent = Native.Write(fd, data[..n]);
            if (sent <= 0) throw new IOException($"send failed with {Native.Error}");
            data = data[sent..];
            if (mode != Fragments.Whole && random.Next(8) == 0) Thread.Yield();
        }
    }

    static void ReadExact(nint fd, Span<byte> destination)
    {
        while (!destination.IsEmpty)
        {
            int n = Native.Read(fd, destination);
            if (n == 0) throw new IOException($"end of stream with {destination.Length} bytes owed");
            if (n < 0) throw new IOException($"receive failed with {Native.Error} and {destination.Length} bytes owed");
            destination = destination[n..];
        }
    }

    static void Exchange(nint fd, Random random, byte[] frame, Fragments mode)
    {
        Send(fd, random, frame, mode);
        Span<byte> reply = frame.Length <= 1024 ? stackalloc byte[frame.Length] : new byte[frame.Length];
        ReadExact(fd, reply);
        if (!reply.SequenceEqual(frame)) throw new IOException("echo mismatch");
    }

    // The server ended the stream on purpose. Either a clean end or a reset is acceptable.
    static void ExpectClosed(nint fd, bool cleanOnly)
    {
        Span<byte> one = stackalloc byte[1];
        int n = Native.Read(fd, one);
        if (n > 0) throw new IOException("data after the server closed");
        if (n < 0 && (cleanOnly || Native.Error is not (104 or 54 or 10054 or 10053 or 32)))
            throw new IOException($"expected {(cleanOnly ? "a clean end of stream" : "a close")}, got error {Native.Error}");
    }

    static void Session(int port, Random random, Tally tally)
    {
        nint fd;
        try { fd = Native.Connect(port); }
        catch (Exception ex) { throw new IOException("connect: " + ex.Message); }
        bool aborted = false;
        Interlocked.Increment(ref tally.Connections);
        try
        {
            var mode = (Fragments)random.Next(3);
            int steps = random.Next(1, tally.MaxSteps);
            for (int step = 0; step < steps; step++)
            {
                int roll = random.Next(100);
                if (roll < 45)
                {
                    // One to six pipelined echoes in a single stream of bytes.
                    int count = random.Next(1, 7);
                    var frames = new byte[count][];
                    int total = 0;
                    for (int i = 0; i < count; i++)
                    {
                        var payload = new byte[random.Next(0, random.Next(4) == 0 ? MaxFrame : 64)];
                        random.NextBytes(payload);
                        frames[i] = Frame(Echo, payload);
                        total += frames[i].Length;
                    }
                    var stream = new byte[total];
                    int at = 0;
                    foreach (var frame in frames) { frame.CopyTo(stream, at); at += frame.Length; }
                    bool half = random.Next(12) == 0;
                    if (mode == Fragments.Bytes && total > 600) mode = Fragments.Random;
                    Send(fd, random, stream, mode);
                    if (half) { Native.shutdown(fd, 1); Interlocked.Increment(ref tally.Halves); }
                    var reply = new byte[total];
                    ReadExact(fd, reply);
                    if (!reply.AsSpan().SequenceEqual(stream)) throw new IOException("pipelined echo mismatch");
                    Interlocked.Add(ref tally.Frames, count);
                    Interlocked.Add(ref tally.Bytes, total);
                    if (half) { ExpectClosed(fd, cleanOnly: true); return; }
                }
                else if (roll < 60)
                {
                    int size = random.Next(1, random.Next(3) == 0 ? MaxBig : 60000);
                    byte seed = (byte)random.Next(256);
                    var request = new byte[5];
                    BinaryPrimitives.WriteInt32LittleEndian(request, size);
                    request[4] = seed;
                    Send(fd, random, Frame(Big, request), mode);
                    int behaviour = random.Next(10);
                    if (behaviour == 0) { Thread.Sleep(random.Next(1, 30)); Interlocked.Increment(ref tally.Stalls); }
                    var chunk = new byte[random.Next(1, 65536)];
                    int position = 0, stop = behaviour == 1 ? random.Next(size) : size;
                    while (position < stop)
                    {
                        int n = Native.Read(fd, chunk.AsSpan(0, Math.Min(chunk.Length, size - position)));
                        if (n <= 0) throw new IOException($"large reply ended at {position} of {size} with {(n == 0 ? 0 : Native.Error)}");
                        for (int i = 0; i < n; i++)
                            if (chunk[i] != Pattern(seed, position + i)) throw new IOException($"large reply corrupt at {position + i}");
                        position += n;
                        if (behaviour == 2 && random.Next(16) == 0) Thread.Sleep(1);
                    }
                    Interlocked.Add(ref tally.Bytes, position);
                    Interlocked.Increment(ref tally.Frames);
                    // Walk away from a reply the server is still writing.
                    if (behaviour == 1)
                    {
                        aborted = random.Next(2) == 0;
                        if (!aborted) Interlocked.Increment(ref tally.Walked);
                        return;
                    }
                }
                else if (roll < 70)
                {
                    Send(fd, random, Frame(Timer, [(byte)random.Next(0, 12)]), mode);
                    var reply = new byte[3];
                    ReadExact(fd, reply);
                    if (!reply.AsSpan().SequenceEqual(TimerReply)) throw new IOException("timer reply mismatch");
                    Interlocked.Increment(ref tally.Frames);
                }
                else if (roll < 78)
                {
                    // Reads pause on the server while this echo is already in flight.
                    Send(fd, random, Frame(Pause, [(byte)random.Next(0, 12)]), mode);
                    var payload = new byte[random.Next(0, 200)];
                    random.NextBytes(payload);
                    Exchange(fd, random, Frame(Echo, payload), mode);
                    Interlocked.Add(ref tally.Frames, 2);
                }
                else if (roll < 84)
                {
                    var payload = new byte[random.Next(0, 300)];
                    random.NextBytes(payload);
                    var frame = Frame(CloseAfter, payload);
                    if (random.Next(2) == 0)
                    {
                        // Bytes the server will never read follow the request in the
                        // same send. The reply and a clean end of stream must still arrive.
                        var trailing = new byte[random.Next(1, 20000)];
                        random.NextBytes(trailing);
                        byte[] stream = [.. frame, .. trailing];
                        Send(fd, random, stream, Fragments.Whole);
                        var reply = new byte[frame.Length];
                        try
                        {
                            ReadExact(fd, reply);
                            if (!reply.AsSpan().SequenceEqual(frame)) throw new IOException("echo mismatch");
                            ExpectClosed(fd, cleanOnly: true);
                        }
                        catch (IOException ex)
                        {
                            // Count instead of failing when asked to measure how often the reply is lost.
                            if (Environment.GetEnvironmentVariable("CHAOS_COUNT_TRAILING") != "1") throw new IOException("close with unread input: " + ex.Message);
                            Interlocked.Increment(ref tally.TrailingLost);
                        }
                        Interlocked.Increment(ref tally.Trailing);
                    }
                    else
                    {
                        Exchange(fd, random, frame, mode);
                        ExpectClosed(fd, cleanOnly: true);
                    }
                    Interlocked.Increment(ref tally.Frames);
                    return;
                }
                else if (roll < 88)
                {
                    Send(fd, random, Frame(AbortNow, []), mode);
                    ExpectClosed(fd, cleanOnly: false);
                    return;
                }
                else if (roll < 92)
                {
                    Send(fd, random, Frame(Throw, []), mode);
                    ExpectClosed(fd, cleanOnly: false);
                    Interlocked.Increment(ref tally.Throws);
                    return;
                }
                else if (roll < 94)
                {
                    // An oversized length. The server must drop the connection.
                    Send(fd, random, [0xff, 0xff, 0, 0], Fragments.Whole);
                    ExpectClosed(fd, cleanOnly: false);
                    return;
                }
                else if (roll < 97)
                {
                    // Leave in the middle of a frame, cleanly or with a reset.
                    var frame = Frame(Echo, new byte[random.Next(8, 2000)]);
                    Send(fd, random, frame.AsSpan(0, random.Next(1, frame.Length)), mode);
                    aborted = random.Next(2) == 0;
                    // Diagnostic overrides: force one kind of departure, optionally after a pause.
                    if (Environment.GetEnvironmentVariable("CHAOS_MIDFRAME") is { } forced)
                    {
                        aborted = forced.StartsWith("reset");
                        if (forced.EndsWith("-delay")) Thread.Sleep(5);
                    }
                    Interlocked.Increment(ref aborted ? ref tally.MidReset : ref tally.MidClean);
                    return;
                }
                else
                {
                    // Connect and leave without a byte, or idle briefly first.
                    if (random.Next(2) == 0) Thread.Sleep(random.Next(0, 5));
                    aborted = random.Next(2) == 0;
                    return;
                }
            }
        }
        finally
        {
            if (aborted) { Native.Abort(fd); Interlocked.Increment(ref tally.Resets); }
            else Native.Close(fd);
        }
    }
}
