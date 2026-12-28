using System.Runtime.InteropServices;
using Rill;
using static System.Diagnostics.Stopwatch;

// Diagnostic only. All descriptors are connected IPv4 loopback pairs.
// Measure scheduler wakes separately from socket readiness and idle scans.
static partial class PollerStudy
{
    const int StudyCapacity = Options.MaxEventsPerPoll;
    const int Samples = 128;
    const int Warm = 16;
    static long Key(int i) => (1L << 32) | (uint)(i + 1);
    static void Check(bool ok)
    {
        if (!ok) throw new IOException("Poller study invariant failed");
    }

    public static void Run()
    {
        string platform = OperatingSystem.IsLinux() ? "linux" : OperatingSystem.IsMacOS() ? "macos" : "windows";
        Console.WriteLine($"machine={platform} arch={RuntimeInformation.ProcessArchitecture} " +
            $"cpus={Environment.ProcessorCount} frequency={Frequency} runtime={RuntimeInformation.FrameworkDescription} " +
            $"os={RuntimeInformation.OSDescription}");
        Console.WriteLine("case,connections,run,ops_per_sample,early_returns,elapsed_ticks");
        for (int run = 1; run <= 3; run++)
        {
            foreach (int size in run == 2 ? new[] { 512, 64, 1, 0 } : new[] { 0, 1, 64, 512 })
                Poll(size, run);
            if (OperatingSystem.IsLinux()) CompareAccept(run);
            if (OperatingSystem.IsMacOS())
            {
                CompareChanges(run);
                CompareImmediate(run);
            }
        }
    }

    static void Print(string name, int count, int run, int ops, int early, long[] ticks)
    {
        Check(ticks.Length + early == Samples && ticks.All(t => t >= 0));
        Console.WriteLine($"{name},{count},{run},{ops},{early}," + string.Join(" ", ticks));
    }

    sealed class Pairs : IDisposable
    {
        internal readonly List<nint> Servers = new();
        internal readonly List<nint> Clients = new();
        internal Pairs(int count)
        {
            nint listener = Native.Listen(0, false, out int port);
            try
            {
                for (int i = 0; i < count; i++)
                {
                    Clients.Add(Native.Connect(port));
                    // Client connect can precede server-side admission. Only
                    // the setup path retries here, outside the timed blocks.
                    long deadline = GetTimestamp() + Frequency * 2;
                    nint server;
                    while ((server = Native.Accept(listener)) == -1)
                    {
                        int code = Native.Error;
                        if (GetTimestamp() >= deadline) throw new TimeoutException($"Accept, last error {code}");
                        Thread.Yield();
                    }
                    Servers.Add(server);
                }
            }
            catch { Dispose(); throw; }
            finally { Native.Close(listener); }
        }

        public void Dispose()
        {
            foreach (var fd in Clients) Native.Close(fd);
            foreach (var fd in Servers) Native.Close(fd);
        }
    }

    static void Poll(int size, int run)
    {
        using var pairs = new Pairs(size);
        using var poller = Poller.Create(EpollMode.Level);
        for (int i = 0; i < size; i++) poller.Arm(pairs.Servers[i], false, true, Key(i));
        Span<long> events = stackalloc long[StudyCapacity];
        Span<byte> scratch = stackalloc byte[StudyCapacity * Poller.MaxEventBytes];
        long[] ticks = new long[Samples];
        const int ops = 32;
        for (int i = -Warm; i < Samples; i++)
        {
            long start = GetTimestamp();
            for (int j = 0; j < ops; j++) Check(poller.Wait(events, 0, scratch) == 0);
            if (i >= 0) ticks[i] = GetTimestamp() - start;
        }
        Print("idle", size, run, ops, 0, ticks);
        if (OperatingSystem.IsWindows() && run == 2) ComparePort(pairs, run);
        if (size != 0 && run == 2) Wake(poller, pairs, run, true);
        Wake(poller, pairs, run, false);
        if (size != 0 && run != 2) Wake(poller, pairs, run, true);
        if (OperatingSystem.IsWindows() && run != 2) ComparePort(pairs, run);
    }

    static void Wake(Poller poller, Pairs pairs, int run, bool socket)
    {
        using var go = new AutoResetEvent(false);
        using var done = new AutoResetEvent(false);
        long started = 0, sent = 0;
        bool stop = false;
        Exception? error = null;
        var sender = new Thread(() =>
        {
            try
            {
                while (go.WaitOne())
                {
                    if (Volatile.Read(ref stop)) return;
                    long target = Volatile.Read(ref started) + Frequency / 4000;
                    while (GetTimestamp() < target) Thread.SpinWait(1);
                    sent = GetTimestamp();
                    if (socket) Check(Native.Write(pairs.Clients[0], "x"u8) == 1);
                    else poller.Wake();
                    done.Set();
                }
            }
            catch (Exception ex) { error = ex; done.Set(); }
        });
        sender.Start();
        List<long> ticks = new(Samples);
        int early = 0;
        try
        {
            Span<long> events = stackalloc long[StudyCapacity];
            Span<byte> scratch = stackalloc byte[StudyCapacity * Poller.MaxEventBytes];
            Span<byte> data = stackalloc byte[1];
            for (int i = -Warm; i < Samples; i++)
            {
                Volatile.Write(ref started, GetTimestamp());
                go.Set();
                int n = poller.Wait(events, 25000, scratch);
                long end = GetTimestamp();
                if (!done.WaitOne(5000)) throw new TimeoutException("Sender");
                if (error != null) throw new IOException("Sender failed", error);
                // A timeout can win the race. Keep its count separate and
                // always drain the outstanding wake before the next sample.
                if (i >= 0)
                {
                    if (end < sent || (socket && n == 0)) early++;
                    else ticks.Add(end - sent);
                }
                if (socket)
                {
                    long deadline = GetTimestamp() + Frequency;
                    while (n == 0 && GetTimestamp() < deadline) n = poller.Wait(events, 25000, scratch);
                    Check(n == 1 && events[0] == Key(0));
                    Check(Native.Read(pairs.Servers[0], data) == 1 && data[0] == 'x');
                    if (!poller.Persistent) poller.Arm(pairs.Servers[0], false, false, Key(0));
                }
                else Check(n == 0);
                Check(poller.Wait(events, 0, scratch) == 0);
            }
        }
        finally
        {
            Volatile.Write(ref stop, true);
            go.Set();
            sender.Join();
        }
        Print(socket ? "socket" : poller is WakePort ? "iocp" : "wake", pairs.Servers.Count, run, 1, early, ticks.ToArray());
    }
}
