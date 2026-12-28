using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Lab;

// Sample the child from the load generator. Do not create a sampler thread
// in the server or count the generator's own runtime and network activity.
static class ThreadCensus
{
    [DllImport("kernel32", SetLastError = true)]
    static extern SafeWaitHandle OpenThread(uint access, int inherit, int id);
    [DllImport("kernel32")]
    static extern int GetThreadDescription(SafeWaitHandle thread, out nint name);
    [DllImport("kernel32")]
    static extern nint LocalFree(nint address);

    static string Name(int pid, int id)
    {
        if (OperatingSystem.IsLinux()) return File.ReadAllText($"/proc/{pid}/task/{id}/comm").TrimEnd();
        const uint QueryLimitedInformation = 0x0800;
        using var handle = OpenThread(QueryLimitedInformation, 0, id);
        if (handle.IsInvalid) throw new Win32Exception(Marshal.GetLastPInvokeError());
        Marshal.ThrowExceptionForHR(GetThreadDescription(handle, out nint name));
        try { return Marshal.PtrToStringUni(name) ?? ""; }
        finally { LocalFree(name); }
    }

    internal static void Run(int workers)
    {
        if (!OperatingSystem.IsWindows() && !OperatingSystem.IsLinux()) throw new PlatformNotSupportedException();
        const int Capacity = 4096;
        Environment.SetEnvironmentVariable("RILL_API", "inline-timed");
        Environment.SetEnvironmentVariable("RILL_TIMERS", "HierarchicalWheel");
        Environment.SetEnvironmentVariable("RILL_LIMIT", Capacity.ToString());
        Environment.SetEnvironmentVariable("RILL_IDLE_MS", null);
        Environment.SetEnvironmentVariable("RILL_GC", "server");
        Environment.SetEnvironmentVariable("RILL_GC_REPORT", "1");
        using var remote = new Remote("ws", "Balanced", workers.ToString());
        using var child = Process.GetProcessById(remote.Pid);
        var expected = Enumerable.Range(0, workers).Select(i => $"Rill {i}").Append("Rill accept").ToArray();
        var owners = new Dictionary<string, int>();
        var peers = new List<Peer>(Capacity);
        string backend = OperatingSystem.IsWindows()
            ? Environment.GetEnvironmentVariable("RILL_RIO") == "1" ? "rio" :
                Environment.GetEnvironmentVariable("RILL_IOCP_ZERO") == "1" ? "iocp-zero" :
                Environment.GetEnvironmentVariable("RILL_IOCP") == "1" ? "iocp" : "wsapoll"
            : Environment.GetEnvironmentVariable("RILL_RING") == "1" ? "io_uring" : "epoll";
        bool collect = Environment.GetEnvironmentVariable("RILL_CENSUS_GC") == "1";

        void Checkpoint(string phase, int active, int verified = 0)
        {
            // In memory trials force collection before the baseline for
            // the CPU delta. Never charge a forced GC to the update loop.
            var state = remote.Sample(collect && phase is "start" or "idle");
            if (state.Stats.Active != active || state.Stats.Rejected != 0 || state.Stats.Faults != 0)
                throw new IOException("Unexpected WebSocket server state");
            child.Refresh();
            var threads = child.Threads;
            var cpu = new Dictionary<string, double>();
            foreach (ProcessThread thread in threads)
            {
                using (thread)
                {
                    string name;
                    try { name = Name(child.Id, thread.Id); }
                    // A runtime helper may exit after OS enumeration. Any missing
                    // Rill owner still fails the identity check below.
                    catch (IOException) when (OperatingSystem.IsLinux() && !Directory.Exists($"/proc/{child.Id}/task/{thread.Id}")) { continue; }
                    catch (Win32Exception e) when (e.NativeErrorCode == 87 && OperatingSystem.IsWindows()) { continue; }
                    if (!name.StartsWith("Rill ", StringComparison.Ordinal)) continue;
                    if (phase == "start") owners.Add(name, thread.Id);
                    if (!owners.TryGetValue(name, out int id) || id != thread.Id)
                        throw new IOException($"Unexpected or replaced event loop {name}");
                    cpu.Add(name, thread.TotalProcessorTime.TotalMilliseconds);
                }
            }
            if (cpu.Count != expected.Length || !expected.All(cpu.ContainsKey))
                throw new IOException($"Expected {workers} workers and one acceptor, observed {string.Join(", ", cpu.Keys)}");
            Console.WriteLine(string.Join(",", backend, workers, phase, active, verified, threads.Count, cpu.Count,
                state.Rss, state.Cpu / (double)TimeSpan.TicksPerMillisecond, cpu["Rill accept"],
                expected.Take(workers).Sum(name => cpu[name]), state.Heap, state.Gen0));
        }

        Console.WriteLine("engine,workers,mode,active,verified,process_threads,rill_threads,rss_bytes,process_ms,accept_ms,workers_ms,heap_bytes,gen0");
        try
        {
            remote.Sample(); // warm up the control channel
            Checkpoint("start", 0);
            foreach (int target in new[] { 1024, Capacity })
            {
                while (peers.Count < target)
                {
                    var peer = new Peer(remote.Port);
                    peers.Add(peer);
                    peer.Upgrade();
                    peer.Update(peers.Count);
                    peer.Verify();
                }
                Checkpoint("idle", target);
            }

            // A fixed amount of work, with one credit on each socket. CPU
            // counters are cumulative. Compare the two 4096-socket samples.
            const int Group = 16, Passes = 32;
            for (int pass = 0; pass < Passes; pass++)
            for (int first = 0; first < Capacity; first += Group)
            {
                for (int j = first; j < first + Group; j++) peers[j].Update(j % 17 - 8);
                for (int j = first; j < first + Group; j++) peers[j].Verify();
            }
            Checkpoint("updated", Capacity, Capacity * Passes);
            foreach (var peer in peers) peer.Goodbye();
            if (!SpinWait.SpinUntil(() => remote.Sample().Stats.Active == 0, 5000))
                throw new TimeoutException("Live sessions remain after close");
            Checkpoint("closed", 0);
        }
        finally { foreach (var peer in peers) peer.Dispose(); }
    }
}
