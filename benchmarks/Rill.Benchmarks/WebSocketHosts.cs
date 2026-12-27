// One shared process for normal pressure runs. For the Linux locality
// diagnostic route requests to independent, single-worker TCP endpoints.
// The measured loop and per-connection protocol stay the same.
internal sealed class WebSocketHosts : IDisposable
{
    readonly List<RuntimePeer> hosts = [];
    internal int[] Pids { get; }
    internal RuntimePeer Single => hosts.Single();
    internal int Port(int ordinal) => hosts[ordinal % hosts.Count].Port;
    internal TimeSpan UserCpu => TimeSpan.FromTicks(hosts.Sum(h => h.UserCpu.Ticks));

    internal WebSocketHosts(string engine, int workers, int idle, int clients, int[]? cpus)
    {
        try
        {
            if (cpus == null) hosts.Add(new RuntimePeer(engine, "ws", workers, idle, clients));
            else
            {
                if (engine is not ("match-aot" or "match-aot-wheel" or "match-tokio" or "match-cpp") ||
                    cpus.Length != workers || clients % workers != 0)
                    throw new ArgumentException("Expected one CPU per matched single-worker process");
                foreach (int cpu in cpus)
                    hosts.Add(new RuntimePeer(engine, "ws", 1, idle, clients / workers, cpu));
            }
            Pids = hosts.Select(h => h.Pid).ToArray();
        }
        catch { Dispose(); throw; }
    }

    internal Snapshot Sample()
    {
        if (hosts.Count == 1) return Single.Sample();
        long cpu = 0, rss = 0;
        foreach (var host in hosts)
        {
            var snapshot = host.Sample();
            cpu += snapshot.Cpu;
            rss += snapshot.Rss;
        }
        // Sum of RSS counts shared pages in every process that maps them.
        return new(default, cpu, rss, 0, 0, 0, 0);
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
