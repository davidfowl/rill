using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using Rill;

// ConnectionOutput sends from any thread. Each connection greets with c.Write and then
// hands its output to a function that can use any thread.
static class OutputTests
{
    struct State(Func<ConnectionOutput, Task> app, int limit, bool fromCaller)
    {
        internal readonly Func<ConnectionOutput, Task> App = app;
        internal readonly int Limit = limit;
        internal readonly bool FromCaller = fromCaller;
        internal ConnectionOutput? Output = null;
        internal int Wakes = 0;
    }

    struct Protocol : IProtocol<State>
    {
        public static void OnOpen(ref ConnectionContext c, ref State s)
        {
            var output = s.Output = c.CreateOutput(s.Limit, s.FromCaller);
            c.Write("hi"u8.ToArray());
            // Starts at once, so its first bytes would pass the greeting if they could.
            _ = s.App(output);
        }
        public static void OnRead(ref ConnectionContext c, ref State s, ReadOnlySpan<byte> input) => c.Consume(input.Length);
        public static void OnWake(ref ConnectionContext c, ref State s)
        {
            s.Output!.Flush(ref c);
            // An app may wake a connection for reasons of its own, so most wakes here are ones
            // that no send asked for.
            if (++s.Wakes % 4 != 0) c.GetWaker().Wake();
        }
        public static void OnWritable(ref ConnectionContext c, ref State s) => s.Output!.Flush(ref c);
        public static void OnClose(ref ConnectionContext c, ref State s) => s.Output?.Close();
    }

    static void Check(bool value, string reason)
    {
        if (!value) throw new Exception("Connection output: " + reason);
    }

    static Server<Protocol, State> Serve(Options options, bool fromCaller, Func<ConnectionOutput, Task> app, int limit = 64 * 1024) =>
        new(options, () => new(app, limit, fromCaller));

    static async Task<NetworkStream> Connect(Server<Protocol, State> server)
    {
        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { ReceiveBufferSize = 16 * 1024 };
        await socket.ConnectAsync(IPAddress.Loopback, server.Port);
        var stream = new NetworkStream(socket, ownsSocket: true);
        var greeting = new byte[2];
        await stream.ReadExactlyAsync(greeting);
        Check(greeting.AsSpan().SequenceEqual("hi"u8), "the greeting goes first");
        return stream;
    }

    static async Task Ended(Server<Protocol, State> server)
    {
        for (int i = 0; i < 500 && server.Stats.Active != 0; i++) await Task.Delay(10);
        Check(server.Stats is { Active: 0, Faults: 0 }, $"left {server.Stats}");
    }

    static volatile string progress = "";
    internal static void Run()
    {
        var options = Enum.GetValues<Scheduling>().Select(policy => new Options { Workers = 2, Policy = policy, MaxResponseBytes = 3000 }).ToList();
        if (OperatingSystem.IsLinux()) options.Add(new() { Workers = 2, BalancedPoll = EpollMode.Edge });
        if (OperatingSystem.IsWindows()) options.Add(new() { Workers = 2, UseIocp = true });
        Parallel.ForEach(options, new ParallelOptions { MaxDegreeOfParallelism = 2 }, option =>
        {
            foreach (bool fromCaller in (bool[])[true, false])
            {
                var parts = new Dictionary<string, Task>
                {
                    ["order"] = Order(option, fromCaller), ["limit"] = Limit(option, fromCaller),
                    ["closes"] = Closes(option, fromCaller), ["quiet"] = Quiet(option, fromCaller),
                };
                var clock = System.Diagnostics.Stopwatch.StartNew();
                foreach (var (name, part) in parts) _ = part.ContinueWith(_ => Console.WriteLine($"Connection output: {option.Policy} {fromCaller} {name} {clock.Elapsed.TotalSeconds:F1} s"));
                if (!Task.WhenAll(parts.Values).Wait(100_000))
                    throw new TimeoutException($"Connection output: {option.Policy} {fromCaller}: {string.Join(", ", parts.Where(p => !p.Value.IsCompleted).Select(p => p.Key))}. {progress}");
            }
        });
        Console.WriteLine("Connection output: order, concurrent senders, limits and closes passed");
    }

    // Several threads send records of many sizes. Each sender's own records stay in order.
    static async Task Order(Options options, bool fromCaller)
    {
        const int Senders = 4, Records = 1500, Clients = 3;
        using var server = Serve(options, fromCaller, async output =>
        {
            await Task.WhenAll(Enumerable.Range(0, Senders).Select(id => Task.Run(async () =>
            {
                var random = new Random(id);
                var body = new byte[9000];
                for (int i = 0; i < Records; i++)
                {
                    int length = i % 100 == 0 ? 9000 : random.Next(0, 200);
                    body.AsSpan(0, length).Fill((byte)(id * 31 + i));
                    var head = new byte[12];
                    BinaryPrimitives.WriteInt32LittleEndian(head, id);
                    BinaryPrimitives.WriteInt32LittleEndian(head.AsSpan(4), i);
                    BinaryPrimitives.WriteInt32LittleEndian(head.AsSpan(8), length);
                    Check(await output.SendAsync(head, body.AsSpan(0, length), more: i % 3 == 0), "send while open");
                }
            })));
            output.Complete();
            Check(!await output.SendAsync("late"u8), "send after complete");
        });
        await Task.WhenAll(Enumerable.Range(0, Clients).Select(async _ =>
        {
            using var stream = await Connect(server);
            var input = new BufferedStream(stream, 4096);
            var next = new int[Senders];
            var head = new byte[12];
            for (int n = 0; n < Senders * Records; n++)
            {
                await input.ReadExactlyAsync(head);
                int id = BinaryPrimitives.ReadInt32LittleEndian(head), i = BinaryPrimitives.ReadInt32LittleEndian(head.AsSpan(4));
                var body = new byte[BinaryPrimitives.ReadInt32LittleEndian(head.AsSpan(8))];
                await input.ReadExactlyAsync(body);
                Check(next[id]++ == i && !body.AsSpan().ContainsAnyExcept((byte)(id * 31 + i)), "order and contents");
            }
            Check(input.ReadByte() == -1, "graceful close");
        }));
        await Ended(server);
    }

    // A client that does not read makes the sender wait, and reading lets it go on.
    static async Task Limit(Options options, bool fromCaller)
    {
        const int Max = 100_000, Chunk = 10_000, Total = 20_000_000;
        int most = 0, sent = 0;
        using var server = Serve(options, fromCaller, async output =>
        {
            for (; sent < Total; Volatile.Write(ref sent, sent + Chunk))
            {
                var wait = output.SendAsync(new byte[Chunk]);
                Volatile.Write(ref most, Math.Max(most, output.PendingBytes));
                await wait;
            }
            output.Complete();
        }, Max);
        using var stream = await Connect(server);
        int before = -1;
        while (before != Volatile.Read(ref sent)) { before = Volatile.Read(ref sent); await Task.Delay(100); }
        int highest = Volatile.Read(ref most);
        Check(before < Total && highest is > Max and <= Max + Chunk, $"stopped at {before} with {highest} pending");
        var buffer = new byte[64 * 1024];
        int read = 0, n;
        while ((n = await stream.ReadAsync(buffer)) != 0) read += n;
        Check(read == Total, "everything after a wait");
        await Ended(server);
    }

    // Several threads send one byte each at the same moment, and then nobody sends until the
    // client has them all. No later send can rescue a byte that was left behind.
    static async Task Quiet(Options options, bool fromCaller)
    {
        const int Rounds = 3000, Senders = 3;
        using var start = new Barrier(Senders + 1);
        using var server = Serve(options, fromCaller, async output =>
        {
            await output.SendAsync("!"u8);
            await Task.WhenAll(Enumerable.Range(0, Senders).Select(_ => Task.Factory.StartNew(() =>
            {
                for (int i = 0; i < Rounds; i++)
                {
                    start.SignalAndWait();
                    progress = $"round {i}";
                    output.SendAsync("x"u8).AsTask().Wait();
                }
            }, TaskCreationOptions.LongRunning)));
            output.Complete();
        });
        using var stream = await Connect(server);
        stream.ReadTimeout = 5000;
        await Task.Factory.StartNew(() =>
        {
            Check(stream.ReadByte() == '!', "sent from OnOpen");
            for (int i = 0; i < Rounds; i++)
            {
                start.SignalAndWait();
                for (int n = 0; n < Senders; n++) Check(stream.ReadByte() == 'x', "a byte from each sender");
                if (i % 500 == 499) Console.WriteLine($"  {options.Policy} {fromCaller} round {i + 1} at {Environment.TickCount64 % 1_000_000} ms");
            }
            Check(stream.ReadByte() == -1, "nothing more");
        }, TaskCreationOptions.LongRunning);
        await Ended(server);
    }

    // Clients vanish while several threads send. Every sender must be told.
    static async Task Closes(Options options, bool fromCaller)
    {
        const int Clients = 60, Senders = 3;
        int told = 0;
        using var server = Serve(options, fromCaller, output => Task.WhenAll(Enumerable.Range(0, Senders).Select(id => Task.Run(async () =>
        {
            for (int i = 0; await output.SendAsync(new byte[id * 700 + 1], more: i % 2 == 0); i++)
                if (id == 0 && i == 2000) output.Abort();
            Interlocked.Increment(ref told);
        }))), 20_000);
        await Task.WhenAll(Enumerable.Range(0, Clients).Select(async id =>
        {
            using var stream = await Connect(server);
            if (id % 3 == 0) stream.Socket.LingerState = new(true, 0);
            await Task.Delay(id % 7);
        }));
        await Ended(server);
        for (int i = 0; i < 500 && told != Clients * Senders; i++) await Task.Delay(10);
        Check(told == Clients * Senders, $"told {told}");
    }
}
