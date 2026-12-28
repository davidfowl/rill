// Compare one process with independent, single-worker TCP endpoints. Route
// each connection once at setup. The timed loop has no routing or proxy.
internal sealed class RuntimeHosts : IEndpoint, IDisposable
{
    readonly List<RuntimePeer> hosts = [];
    internal int[] Pids { get; }
    internal RuntimePeer Single => hosts.Single();
    public int Port => Single.Port;
    public int PortFor(int ordinal) => hosts[ordinal % hosts.Count].Port;
    internal TimeSpan UserCpu => TimeSpan.FromTicks(hosts.Sum(h => h.UserCpu.Ticks));

    internal RuntimeHosts(string engine, string work, int workers, int idle, int clients, int[]? cpus)
    {
        try
        {
            if (cpus == null) hosts.Add(new RuntimePeer(engine, work, workers, idle, clients));
            else
            {
                if (!(RuntimePeer.SharedOnly(engine) || engine is "match-aot" or "match-aot-wheel" or
                    "match-aot-speed-wheel" or "match-tokio" or "match-cpp") ||
                    cpus.Length != workers || clients % workers != 0 ||
                    Environment.GetEnvironmentVariable("RILL_SERVER_CPUS") != null ||
                    Environment.GetEnvironmentVariable("RILL_WS_WORKER_CPUS") != null ||
                    Environment.GetEnvironmentVariable("RILL_NET_CPUS") != null)
                    throw new ArgumentException("Expected one CPU per matched single-worker process");
                foreach (int cpu in cpus)
                    hosts.Add(new RuntimePeer(engine, work, 1, idle, clients / workers, cpu));
            }
            Pids = hosts.Select(h => h.Pid).ToArray();
        }
        catch { Dispose(); throw; }
    }

    public Snapshot Sample(bool collect = false)
    {
        if (collect) throw new NotSupportedException();
        if (hosts.Count == 1) return Single.Sample();
        long cpu = 0, rss = 0, high = 0;
        foreach (var host in hosts)
        {
            var snapshot = host.Sample();
            cpu += snapshot.Cpu;
            rss += snapshot.Rss;
            high += snapshot.High;
        }
        // Sum of RSS counts shared pages in every process that maps them.
        // Peaks need not coincide. Their sum is an upper bound.
        return new(default, cpu, rss, high, 0, 0, 0);
    }

    public void Dispose()
    {
        List<Exception>? errors = null;
        foreach (var host in hosts)
        {
            try { host.Dispose(); }
            catch (Exception ex) { (errors ??= []).Add(ex); }
        }
        if (errors != null) throw new AggregateException(errors);
    }
}
