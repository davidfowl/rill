using System.Runtime.CompilerServices;
using System.Text;
using Lab;
using Rill;
using Rill.Async;

static class AsyncTests
{
    static void Check(bool value, string reason)
    {
        if (!value) throw new Exception("Async: " + reason);
    }

    static void Wait(Func<bool> done, string reason)
    {
        if (!SpinWait.SpinUntil(done, 5000)) throw new TimeoutException("Async: " + reason);
    }

    static bool OnWorker => Thread.CurrentThread.Name?.StartsWith("Rill ", StringComparison.Ordinal) == true;

    internal static void Run()
    {
        foreach (var policy in Enum.GetValues<Scheduling>())
            RunBackend(new() { Workers = 3, Policy = policy, CaptureFaults = true });
        RunBackend(new() { Workers = 3, LazyPause = false, CaptureFaults = true });
        RunBackend(new() { Workers = 2, FinishReadyBatch = true, CaptureFaults = true });
        if (OperatingSystem.IsLinux())
            RunBackend(new() { Workers = 2, BalancedPoll = EpollMode.Edge, CaptureFaults = true });
        RunBackend(new() { Workers = 2, ConnectionTimers = TimerIndex.HierarchicalWheel, CaptureFaults = true });
        if (OperatingSystem.IsWindows()) RunBackend(new() { Workers = 2, UseIocp = true, CaptureFaults = true });
        if (OperatingSystem.IsLinux() && Environment.GetEnvironmentVariable("RILL_TEST_RING") == "1")
            RunBackend(new() { Workers = 2, UseIoUring = true, CaptureFaults = true });
        Console.WriteLine("Async handlers: framing, pipelining, foreign awaits, backpressure, faults, close and shutdown passed");
    }

    static void RunBackend(Options options)
    {
        Framing(options);
        ForeignAwaits(options);
        Helpers(options);
        LargeWrite(options);
        Cancellation(options);
        Handles();
        Guide(options);
        Overlap(options);
        Endings(options);
        Misuse(options);
        AfterClose(options);
        Shutdown(options);
        WakeStorm(options);
        PausedInput(options);
    }

    // Input that arrives while reads are paused, mixed with wakes that do not
    // resume them, has to be delivered once they do.
    struct Paused { public PausedItem Item; }
    sealed class PausedItem : IThreadPoolWorkItem
    {
        internal readonly byte[] Reply = new byte[1];
        internal ConnectionWaker Waker;
        internal volatile bool Done;
        internal int Round;
        public void Execute()
        {
            for (int i = 0; i < 3; i++) { Waker.Wake(); Thread.SpinWait(200); }
            Done = true;
            Waker.Wake();
        }
    }
    readonly struct PausedProtocol : IProtocol<Paused>
    {
        public static void OnOpen(ref ConnectionContext c, ref Paused state) => state.Item = new() { Waker = c.GetWaker() };
        public static void OnRead(ref ConnectionContext c, ref Paused state, ReadOnlySpan<byte> input)
        {
            if (state.Item.Reply[0] != 0) throw new InvalidOperationException("Read during a pause");
            state.Item.Reply[0] = input[0];
            c.Consume(1);
            c.PauseReads();
            if (++state.Item.Round % 4 == 0) c.ScheduleAfter(TimeSpan.FromMilliseconds(1), 1);
            else ThreadPool.UnsafeQueueUserWorkItem(state.Item, false);
        }
        public static void OnWake(ref ConnectionContext c, ref Paused state)
        {
            if (state.Item.Done) Reply(ref c, ref state);
            // Let the queue grow, so events arrive for connections already in it.
            else Thread.SpinWait(1000);
        }
        public static void OnTimer(ref ConnectionContext c, ref Paused state, int id) => Reply(ref c, ref state);
        static void Reply(ref ConnectionContext c, ref Paused state)
        {
            state.Item.Done = false;
            byte value = state.Item.Reply[0];
            state.Item.Reply[0] = 0;
            c.ResumeReads();
            c.Write(new[] { value }, 0, 1);
        }
    }

    static void PausedInput(Options options)
    {
        using var server = new Server<PausedProtocol, Paused>(options with { Workers = 1 });
        var peers = Enumerable.Range(0, 48).Select(_ => new Peer(server.Port)).ToArray();
        // Keep a second request outstanding so it lands during most pauses.
        foreach (var peer in peers) peer.Send("a"u8);
        for (int round = 1; round <= 60; round++)
        {
            byte[] next = [(byte)('a' + round % 26)], expected = [(byte)('a' + (round - 1) % 26)];
            foreach (var peer in peers) peer.Send(next);
            foreach (var peer in peers) peer.Expect(expected);
        }
        // Leave with a request in progress. The connection must still end.
        foreach (var peer in peers) peer.Dispose();
        Wait(() => server.Stats.Active == 0, "paused connections did not close");
        Check(server.Stats.Faults == 0 && server.Failure == null, $"pause faults={server.Stats.Faults} {server.TakeFault()?.Exception}");
    }

    static void Healthy(AsyncServer server, int faults = 0) => Check(server.Failure == null && server.Stats.Faults == faults,
        $"faults={server.Stats.Faults} expected={faults} failure={server.Failure} captured={server.TakeFault()?.Exception}");

    static async Task Echo(AsyncConnection c)
    {
        while (await c.ReadAsync())
        {
            int length = c.Input.IndexOf((byte)'\n') + 1;
            if (length == 0) continue;
            var line = c.Input[..length].ToArray();
            c.Consume(length);
            _ = c.Input.Length; // Peeking at the next frame must not hide it.
            await c.WriteAsync(line);
        }
    }

    static void Framing(Options options)
    {
        using var server = new AsyncServer(Echo, options with { MaxInputBytes = 4096 });
        using (var peer = new Peer(server.Port))
        {
            peer.Send("spl"u8);
            Wait(() => server.Stats.ReadBytes == 3, "partial read");
            peer.Send("it\none\ntwo\nthr"u8);
            peer.Expect("split\none\ntwo\n"u8);
            peer.Send("ee\n"u8);
            peer.Expect("three\n"u8);
            var line = Encoding.ASCII.GetBytes(new string('x', 4095) + "\n");
            peer.Send(line);
            peer.Expect(line);
        }
        // An unfinished frame that fills the buffer closes the session.
        using (var peer = new Peer(server.Port)) { peer.Send(new byte[4096]); Tests.Closed(peer); }
        Wait(() => server.Stats.Active == 0, "echo did not close");
        Healthy(server);
    }

    // A helper whose ValueTask posts its continuation finishes in the turn that completed
    // its read, so the handler still has the input and no other turn is needed.
    static void Helpers(Options options)
    {
        [AsyncMethodBuilder(typeof(PoolingAsyncValueTaskMethodBuilder<>))]
        static async ValueTask<bool> Fill(AsyncConnection c) => await c.ReadAsync();
        int lost = 0, yields = 0;
        using var server = new AsyncServer(async c =>
        {
            while (await Fill(c))
            {
                if (c.Input.IsEmpty) { Interlocked.Increment(ref lost); continue; }
                byte value = c.Input[0];
                c.Consume(1);
                await c.WriteAsync(new[] { value });
                // Yielding for a long time must not keep the worker.
                while (value == (byte)'y' && Interlocked.Increment(ref yields) < 1_000_000) await Task.Yield();
            }
        }, options);
        using (var spinner = new Peer(server.Port))
        using (var peer = new Peer(server.Port))
        {
            spinner.Send("y"u8);
            for (int i = 0; i < 200; i++) { peer.Send("a"u8); peer.Expect("a"u8); }
            Check(lost == 0, $"{lost} helpers lost the input");
        }
        Interlocked.Add(ref yields, 1_000_000);
        Wait(() => server.Stats.Active == 0, "helpers did not close");
        Healthy(server);
    }

    static void ForeignAwaits(Options options)
    {
        int stray = 0, overlaps = 0;
        using var server = new AsyncServer(async c =>
        {
            int busy = 0;
            void Here()
            {
                if (!OnWorker || SynchronizationContext.Current == null) Interlocked.Increment(ref stray);
                if (Interlocked.Exchange(ref busy, 1) != 0) Interlocked.Increment(ref overlaps);
                Thread.SpinWait(50);
                Volatile.Write(ref busy, 0);
            }
            while (await c.ReadAsync())
            {
                Here();
                byte value = c.Input[0];
                c.Consume(1);
                await Task.Run(() => Thread.SpinWait(100));
                Here();
                await Task.WhenAll(One(), One(), One());
                Here();
                await c.DelayAsync(TimeSpan.FromMilliseconds(1));
                Here();
                await c.WriteAsync(new[] { value });
                Here();
            }
            async Task One()
            {
                await Task.Yield();
                Here();
                await Task.Delay(1);
                Here();
            }
        }, options);
        var peers = Enumerable.Range(0, 32).Select(_ => new Peer(server.Port)).ToArray();
        for (int round = 0; round < 10; round++)
        {
            // More input arrives while each handler waits on something else.
            foreach (var peer in peers) peer.Send("abc"u8);
            foreach (var peer in peers) peer.Expect("abc"u8);
        }
        foreach (var peer in peers) peer.Dispose();
        Wait(() => server.Stats.Active == 0, "foreign awaits did not close");
        Healthy(server);
        Check(stray == 0 && overlaps == 0, $"continuations left the connection. stray={stray} overlaps={overlaps}");
    }

    static void LargeWrite(Options options)
    {
        var body = new byte[8 * 1024 * 1024 + 7];
        new Random(7).NextBytes(body);
        int done = 0;
        using var server = new AsyncServer(async c =>
        {
            await c.WriteAsync(body); // Larger than MaxResponseBytes, so it goes out in chunks.
            Volatile.Write(ref done, 1);
        }, options with { MaxResponseBytes = 1024 * 1024 });
        using var peer = new Peer(server.Port);
        Wait(() => server.Stats.WrittenBytes > 0, "large write did not start");
        Thread.Sleep(20);
        Check(Volatile.Read(ref done) == 0, "write completed before the peer read");
        peer.Expect(body);
        Tests.Closed(peer);
        Healthy(server);
    }

    // One flow reads while another writes. The writer runs inside the read turn
    // without consuming the partial frame.
    // The recipes and promises in docs/async.md.
    static void Guide(Options options)
    {
        Exception? problem = null;
        using var server = new AsyncServer(async c =>
        {
            try
            {
                Check(await c.ReadAsync() && c.Input.Length == 2, "first read");
                c.Consume(1);

                // A finished write gives the buffer back.
                byte[] current = "a"u8.ToArray(), next = new byte[1];
                await c.WriteAsync(current);
                Check(c.Input.IsEmpty, "input after a write");
                current[0] = (byte)'b';
                await c.WriteAsync(current);

                // Prepare one message while another is being sent.
                current[0] = (byte)'c';
                ValueTask sending = c.WriteAsync(current);
                next[0] = (byte)'d';
                await sending;
                (current, next) = (next, current);
                await c.WriteAsync(current);

                // The byte left over comes back. Looking without consuming waits for more.
                Check(await c.ReadAsync() && c.Input.Length == 1, "the rest of the input");
                using var idle = new CancellationTokenSource(TimeSpan.FromMilliseconds(20));
                try
                {
                    if (!await c.ReadAsync(idle.Token)) return;
                    throw new Exception("The same input came back.");
                }
                catch (OperationCanceledException) when (idle.IsCancellationRequested)
                {
                    await c.WriteAsync("timed out\n"u8.ToArray());
                    return;
                }
            }
            catch (Exception ex) { problem = ex; throw; }
        }, options);
        using (var peer = new Peer(server.Port))
        {
            peer.Send("xy"u8);
            peer.Expect("abcdtimed out\n"u8);
        }
        Wait(() => server.Stats.Active == 0, "guide did not close");
        Check(problem == null, $"guide {problem}");
        Healthy(server);

        // A message that can never fit closes the connection.
        using var full = new AsyncServer(async c => { while (await c.ReadAsync()) _ = c.Input.Length; }, options with { MaxInputBytes = 64 });
        using var large = new Peer(full.Port);
        large.Send(new byte[64]);
        Wait(() => full.Stats.Active == 0 && full.Stats.Accepted == 1, "a full buffer did not close");
        Healthy(full);
    }

    static void Handles()
    {
        static void Throws<T>(Action action, string what) where T : Exception
        {
            try { action(); }
            catch (T) { return; }
            throw new Exception(what + " did not throw");
        }
        var slots = new Server<AsyncProtocol, AsyncState>.Slots(1) { MaxResponse = 4 };
        var timers = new Timers { Table = slots };
        int key = slots.Add(new Connection(0, 0) { Input = "xabcdy"u8.ToArray(), Start = 1, End = 5 }, default);
        ref var slot = ref slots.At(key);
        var reader = new ConnectionContext(ref slot, key, timers, 4, reading: true);
        var handle = reader.GetHandle();
        Check(handle.GetContext().Id == reader.Id, "handle ID");
        handle.GetContext().Consume(1);
        Check(slot.Start == 2 && reader.InputMemory.Span.SequenceEqual("bcd"u8), "handle and context share the input");
        Throws<ArgumentOutOfRangeException>(() => handle.GetContext().Consume(4), "consuming past the input");
        Throws<ArgumentOutOfRangeException>(() => handle.GetContext().Write(new byte[5]), "a response over the limit");
        handle.GetContext().Write(new byte[4]);
        Check(slot.Pending.Length == 4, "write through a handle");

        // The callback decides what a handle allows.
        var control = new ConnectionContext(ref slot, key, timers, 4);
        var other = control.GetHandle();
        Check(control.InputMemory.IsEmpty, "input outside OnRead");
        Throws<InvalidOperationException>(() => other.GetContext().Consume(1), "consuming outside OnRead");
        Throws<InvalidOperationException>(() => default(ConnectionHandle).GetContext(), "an empty handle");

        // A handle never reaches the next connection in its slot.
        slots.Remove(key);
        Throws<ObjectDisposedException>(() => handle.GetContext().Abort(), "an ended connection");
        Check(slots.Add(new Connection(0, 0), default) == key, "slot reused");
        Throws<ObjectDisposedException>(() => handle.GetContext().Abort(), "a reused slot");
        Check(!slots.At(key).Closing, "reused slot untouched");
    }

    static void Cancellation(Options options)
    {
        int step = 0;
        using var outside = new CancellationTokenSource();
        using var server = new AsyncServer(async c =>
        {
            async Task Cancelled(ValueTask wait, CancellationToken token, string what)
            {
                try { await wait; }
                catch (OperationCanceledException ex) when (ex.CancellationToken == token)
                {
                    Check(OnWorker, what + " resumed off its worker");
                    return;
                }
                throw new Exception(what + " was not cancelled");
            }
            static async ValueTask Drop(ValueTask<bool> read) => await read;

            // Cancelled from another thread, from a timer and from the handler itself.
            await Cancelled(Drop(c.ReadAsync(outside.Token)), outside.Token, "read");
            using (var timer = new CancellationTokenSource(1)) await Cancelled(Drop(c.ReadAsync(timer.Token)), timer.Token, "timed read");
            using (var own = new CancellationTokenSource())
            {
                var pending = c.ReadAsync(own.Token);
                own.Cancel();
                await Cancelled(Drop(pending), own.Token, "own read");
                // An operation that already ended must not cancel the next one.
                await c.DelayAsync(TimeSpan.FromMilliseconds(1));
                // Nothing starts on a cancelled token, and the connection stays usable.
                await Cancelled(Drop(c.ReadAsync(own.Token)), own.Token, "late read");
                await Cancelled(c.WriteAsync("no"u8.ToArray(), own.Token), own.Token, "late write");
                await Cancelled(c.DelayAsync(TimeSpan.FromHours(1), own.Token), own.Token, "late delay");
            }
            using (var timer = new CancellationTokenSource(1)) await Cancelled(c.DelayAsync(TimeSpan.FromHours(1), timer.Token), timer.Token, "delay");
            // TryReset drops registrations, so the same token has to be registered again.
            using (var reused = new CancellationTokenSource())
            {
                await c.DelayAsync(TimeSpan.FromMilliseconds(1), reused.Token);
                Check(reused.TryReset(), "reset");
                reused.CancelAfter(1);
                await Cancelled(Drop(c.ReadAsync(reused.Token)), reused.Token, "read after reset");
            }
            Volatile.Write(ref step, 1);
            // No input was lost by any of this.
            var echo = new byte[2];
            while (await c.ReadAsync(c.Closed))
            {
                if (c.Input.Length < 2) continue;
                c.Input[..2].CopyTo(echo);
                c.Consume(2);
                await c.WriteAsync(echo, c.Closed);
            }
        }, options);
        using (var peer = new Peer(server.Port))
        {
            Wait(() => server.Stats.Active == 1, "cancellation peer");
            outside.Cancel();
            Wait(() => Volatile.Read(ref step) == 1, $"cancellation stalled {server.TakeFault()?.Exception}");
            peer.Send("a"u8);
            peer.Send("bcd"u8);
            peer.Expect("abcd"u8);
        }
        Wait(() => server.Stats.Active == 0, "cancellation did not close");
        Healthy(server);

        // Race cancellation against completion.
        int cancelled = 0, completed = 0;
        using var racing = new AsyncServer(async c =>
        {
            var one = new byte[1];
            while (true)
            {
                using var timeout = new CancellationTokenSource();
                if (Random.Shared.Next(2) == 0) ThreadPool.UnsafeQueueUserWorkItem(static s => { try { s.Cancel(); } catch (ObjectDisposedException) { } }, timeout, false);
                else timeout.CancelAfter(1);
                try
                {
                    if (!await c.ReadAsync(timeout.Token)) return;
                    Interlocked.Increment(ref completed);
                }
                catch (OperationCanceledException) { Interlocked.Increment(ref cancelled); continue; }
                one[0] = c.Input[0];
                c.Consume(1);
                await c.WriteAsync(one);
            }
        }, options);
        var peers = Enumerable.Range(0, 16).Select(_ => new Peer(racing.Port)).ToArray();
        for (int round = 0; round < 100; round++)
        {
            byte[] value = [(byte)round];
            foreach (var peer in peers) peer.Send(value);
            foreach (var peer in peers) peer.Expect(value);
        }
        foreach (var peer in peers) peer.Dispose();
        Wait(() => racing.Stats.Active == 0, "racing cancellation did not close");
        Healthy(racing);
        Check(completed >= 1600 && cancelled > 0, $"race completed={completed} cancelled={cancelled}");
    }

    static void Overlap(Options options)
    {
        using var server = new AsyncServer(async c =>
        {
            var partial = new TaskCompletionSource();
            var writer = Writer();
            while (await c.ReadAsync())
            {
                int length = c.Input.IndexOf((byte)'\n') + 1;
                if (length == 0) { partial.TrySetResult(); continue; }
                c.Consume(length);
                break;
            }
            await writer;
            await c.WriteAsync("done"u8.ToArray());
            async Task Writer()
            {
                await partial.Task;
                await c.WriteAsync("part"u8.ToArray());
            }
        }, options);
        using var peer = new Peer(server.Port);
        peer.Send("abc"u8);
        peer.Expect("part"u8);
        peer.Send("\n"u8);
        peer.Expect("done"u8);
        Tests.Closed(peer);
        Healthy(server);
    }

    static void Endings(Options options)
    {
        int stalled = 0;
        var body = new byte[32 * 1024 * 1024];
        using var server = new AsyncServer(async c =>
        {
            if (!await c.ReadAsync()) return;
            byte command = c.Input[0];
            c.Consume(1);
            switch (command)
            {
                case (byte)'t': throw new ApplicationException("in a turn");
                case (byte)'f': await Task.Delay(1); throw new ApplicationException("after a foreign await");
                case (byte)'n': await Task.Delay(1).ConfigureAwait(false); throw new ApplicationException("off the context");
                case (byte)'a': c.Abort(); Check(!await c.ReadAsync(), "read after abort"); return;
                case (byte)'i': // An idle timeout that escapes the handler is not a fault.
                    {
                        using var timeout = new CancellationTokenSource(5);
                        await c.ReadAsync(timeout.Token);
                        return;
                    }
                case (byte)'c':
                    {
                        // Finished waits leave nothing behind on their token.
                        using var timeout = new CancellationTokenSource();
                        await c.DelayAsync(TimeSpan.FromMilliseconds(1), timeout.Token);
                        timeout.Cancel();
                        await c.DelayAsync(TimeSpan.FromMilliseconds(5));
                        await c.WriteAsync("ok"u8.ToArray());
                        return;
                    }
                case (byte)'s':
                    {
                        using var timeout = new CancellationTokenSource(50);
                        try { await c.WriteAsync(body, timeout.Token); }
                        catch (OperationCanceledException ex) when (ex.CancellationToken == timeout.Token) { Interlocked.Increment(ref stalled); throw; }
                        return;
                    }
                case (byte)'u': // Return with a write the peer never drains.
                    _ = c.WriteAsync(body, new CancellationTokenSource(50).Token);
                    return;
                case (byte)'r': // Return off the context while something else waits on a read.
                    _ = c.ReadAsync().AsTask();
                    await Task.Delay(1).ConfigureAwait(false);
                    return;
                case (byte)'h': // Suspend inside a helper, then return.
                    await Helper(c);
                    return;
            }
        }, options);
        foreach (var command in "tfn")
            using (var peer = new Peer(server.Port)) { peer.Send([(byte)command]); Tests.Closed(peer); }
        Wait(() => server.Stats.Active == 0, "faulted handlers did not close");
        Healthy(server, 3);
        static async Task Helper(AsyncConnection c)
        {
            await c.DelayAsync(TimeSpan.FromMilliseconds(1));
            await Task.Delay(1).ConfigureAwait(false);
        }
        foreach (var command in "airh")
            using (var peer = new Peer(server.Port)) { peer.Send([(byte)command]); Tests.Closed(peer); }
        using (var peer = new Peer(server.Port)) { peer.Send("c"u8); peer.Expect("ok"u8); Tests.Closed(peer); }
        foreach (var command in "su")
            using (var peer = new Peer(server.Port))
            {
                // The slot stays occupied until the deadline, so admission is visible.
                long written = server.Stats.WrittenBytes;
                peer.Send([(byte)command]);
                Wait(() => server.Stats.WrittenBytes > written, "stalled write did not start");
                Wait(() => server.Stats.Active == 0, "deadline did not cover a stalled write");
            }
        Check(stalled == 1, "stalled write result");
        Healthy(server, 3);
    }

    static void Misuse(Options options)
    {
        using (var twice = new AsyncServer(async c =>
        {
            // The second read reports the same input, since nothing looked at it.
            if (await c.ReadAsync() && await c.ReadAsync()) await c.WriteAsync("w"u8.ToArray());
        }, options))
        using (var peer = new Peer(twice.Port)) { peer.Send("1"u8); peer.Expect("w"u8); }
        int rejected = 0;
        using var server = new AsyncServer(async c =>
        {
            if (!await c.ReadAsync()) return;
            c.Consume(1);
            var pending = c.ReadAsync();
            Expect<InvalidOperationException>(() => _ = c.ReadAsync());
            Expect<ArgumentOutOfRangeException>(() => c.Consume(int.MaxValue));
            await Task.Run(() => Expect<InvalidOperationException>(() => _ = c.WriteAsync(new byte[1])));
            await c.WriteAsync("x"u8.ToArray());
            Check(!await pending, "expected end of stream");
        }, options);
        // Awaiting a pending operation from another thread would race with its completion.
        // Combinators and direct callbacks register in the turn, so they still work.
        using var combined = new AsyncServer(async c =>
        {
            var pending = c.ReadAsync();
            await Task.Run(async () =>
            {
                try { await pending; }
                catch (InvalidOperationException) { Interlocked.Increment(ref rejected); }
            });
            var local = new AsyncLocal<int> { Value = 7 };
            int seen = 0;
            var input = pending.AsTask();
            await Task.WhenAll(input, Task.Delay(1));
            if (!await input || !await c.ReadAsync()) return;
            c.Consume(1);
            var next = c.ReadAsync().GetAwaiter();
            next.OnCompleted(() => seen = local.Value);
            local.Value = 8;
            await c.WriteAsync("y"u8.ToArray());
            while (seen == 0) await c.DelayAsync(TimeSpan.FromMilliseconds(2));
            if (seen == 7) await c.WriteAsync("z"u8.ToArray());
        }, options);
        void Expect<T>(Action action) where T : Exception
        {
            try { action(); }
            catch (T) { Interlocked.Increment(ref rejected); }
        }
        using (var peer = new Peer(server.Port)) { peer.Send("1"u8); peer.Expect("x"u8); }
        Wait(() => server.Stats.Active == 0, "misuse did not close");
        using (var peer = new Peer(combined.Port))
        {
            Wait(() => Volatile.Read(ref rejected) == 4, "off-turn await was accepted");
            peer.Send("1"u8);
            peer.Expect("y"u8);
            peer.Send("2"u8);
            peer.Expect("z"u8);
        }
        Wait(() => combined.Stats.Active == 0, "combined awaits did not close");
        Check(rejected == 4, $"rejected={rejected}");
        Healthy(server);
        Healthy(combined);
    }

    // The connection is gone while the handler waits. The rest still runs, off the worker.
    static void AfterClose(Options options)
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int finished = 0, cancelled = 0;
        using var server = new AsyncServer(async c =>
        {
            using var registration = c.Closed.Register(() => Interlocked.Increment(ref cancelled));
            var read = c.ReadAsync();
            await gate.Task;
            await Task.Yield();
            Check(!OnWorker, "resumed on a worker after close");
            Check(!await read && !await c.ReadAsync(), "read after close");
            try { await c.WriteAsync(new byte[1]); }
            catch (ConnectionClosedException) { Interlocked.Increment(ref finished); }
        }, options);
        new Peer(server.Port).Dispose();
        Wait(() => server.Stats is { Active: 0, Accepted: 1 } && Volatile.Read(ref cancelled) == 1, "peer close unseen");
        gate.SetResult();
        Wait(() => Volatile.Read(ref finished) == 1, "handler stranded after close");
        Healthy(server);

        // Late failures have no connection to fault. Only the unexpected one is reported.
        int expected = 0, unexpected = 0, left = 0;
        EventHandler<UnobservedTaskExceptionEventArgs> watch = (_, e) =>
        {
            foreach (var ex in e.Exception.InnerExceptions)
                if (ex is ApplicationException { Message: "late" }) Interlocked.Increment(ref unexpected);
                else if (ex is ConnectionClosedException or OperationCanceledException) Interlocked.Increment(ref expected);
        };
        TaskScheduler.UnobservedTaskException += watch;
        try
        {
            var late = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            int next = 0;
            using (var failing = new AsyncServer(async c =>
            {
                int kind = Interlocked.Increment(ref next);
                await late.Task;
                Interlocked.Increment(ref left);
                if (kind == 1) throw new ApplicationException("late");
                if (kind == 2) await c.WriteAsync(new byte[1]);
                c.Closed.ThrowIfCancellationRequested();
            }, options))
            {
                for (int i = 0; i < 3; i++) new Peer(failing.Port).Dispose();
                // Accepting and dropping a peer does not close a handler that is not reading.
                Wait(() => Volatile.Read(ref next) == 3, "late handlers did not start");
                failing.Dispose();
                late.SetResult();
                Wait(() => Volatile.Read(ref left) == 3, "late handlers stranded");
                Healthy(failing);
            }
            Wait(() =>
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                return Volatile.Read(ref unexpected) == 1;
            }, "a late failure was lost");
            Check(expected == 0, "an expected ending was reported");
        }
        finally { TaskScheduler.UnobservedTaskException -= watch; }
    }

    static void Shutdown(Options options)
    {
        int started = 0, finished = 0;
        const int Count = 12;
        var server = new AsyncServer(async c =>
        {
            int kind = Interlocked.Increment(ref started) % 3;
            try
            {
                if (kind == 0) await c.ReadAsync();
                else if (kind == 1) await c.DelayAsync(TimeSpan.FromMinutes(5));
                else await Task.Delay(TimeSpan.FromMinutes(5), c.Closed);
            }
            finally { Interlocked.Increment(ref finished); }
        }, options);
        var peers = Enumerable.Range(0, Count).Select(_ => new Peer(server.Port)).ToArray();
        Wait(() => Volatile.Read(ref started) == Count, "handlers did not start");
        server.Dispose();
        Wait(() => Volatile.Read(ref finished) == Count, "handlers stranded by shutdown");
        Healthy(server);
        foreach (var peer in peers) peer.Dispose();
    }

    struct Wakes { public Storm Shared; }
    sealed class Storm { public ConnectionWaker Waker; public volatile bool Ready, Hold, Held; public int Requested, Seen, Late, Closed; }
    readonly struct WakeProtocol : IProtocol<Wakes>
    {
        public static void OnOpen(ref ConnectionContext c, ref Wakes state)
        {
            state.Shared.Waker = c.GetWaker();
            state.Shared.Ready = true;
        }
        public static void OnRead(ref ConnectionContext c, ref Wakes state, ReadOnlySpan<byte> input)
        {
            c.Consume(input.Length);
            c.Close(); // Linger until the peer closes, while wakes keep arriving.
        }
        public static void OnWake(ref ConnectionContext c, ref Wakes state)
        {
            if (state.Shared.Closed != 0) state.Shared.Late++;
            state.Shared.Held = state.Shared.Hold;
            while (state.Shared.Hold) Thread.Sleep(0);
            Volatile.Write(ref state.Shared.Seen, Volatile.Read(ref state.Shared.Requested));
        }
        public static void OnClose(ref ConnectionContext c, ref Wakes state) => Volatile.Write(ref state.Shared.Closed, 1);
    }

    static void WakeStorm(Options options)
    {
        var storm = new Storm();
        using var server = new Server<WakeProtocol, Wakes>(options with { LingerMs = 5000 }, () => new Wakes { Shared = storm });
        var peer = new Peer(server.Port);
        Wait(() => storm.Ready, "waker not published");
        for (int i = 0; i < 2000; i++)
        {
            Interlocked.Increment(ref storm.Requested);
            storm.Waker.Wake();
            if (i % 50 == 0) Wait(() => Volatile.Read(ref storm.Seen) == storm.Requested, "lost wake");
        }
        Wait(() => Volatile.Read(ref storm.Seen) == storm.Requested, "lost final wake");
        peer.Send("x"u8);
        Tests.Closed(peer); // Sends are shut down. The slot now lingers.
        for (int i = 0; i < 500; i++) storm.Waker.Wake();
        Thread.Sleep(10);
        Check(storm.Closed == 0, "a wake cut the graceful close short");
        peer.Dispose();
        Wait(() => server.Stats.Active == 0, "linger did not end");

        // More stale wakes than one inbox pass, then a live one behind them.
        var stale = storm.Waker;
        Volatile.Write(ref storm.Closed, 0);
        // Admission rotates through the workers. Go around to the stale waker's home.
        var peers = new List<Peer>();
        for (int i = 0; i < server.WorkerCount; i++)
        {
            storm.Ready = false;
            peers.Add(new Peer(server.Port));
            Wait(() => storm.Ready, "waker not published after reuse");
        }
        // Hold the worker so every request shares one poller signal.
        storm.Hold = true;
        storm.Waker.Wake();
        Wait(() => storm.Held, "worker not held");
        for (int i = 0; i < 1000; i++) stale.Wake();
        Interlocked.Increment(ref storm.Requested);
        storm.Waker.Wake();
        storm.Hold = false;
        // The held callback can already see this request. Only a second one proves delivery.
        Wait(() => !storm.Held, "live wake stranded behind stale ones");
        Check(storm.Late == 0 && server.Stats.Faults == 0 && server.Failure == null, "stale wake was delivered");
        default(ConnectionWaker).Wake();
        foreach (var open in peers) open.Dispose();
    }
}
