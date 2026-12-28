using System.Diagnostics;

// Outside the timed loop. Clients connect serially before starting their
// threads, so the connection ordinal also identifies the round-robin worker.
sealed class NetworkProbe(RuntimeHosts server, int workers, int[]? replicas) : IDisposable
{
    internal const string Header = "runtime,run,work,workers,clients,warm_s,seconds,operations,ops_s,body_gbps,cpu_s,cpu_cores,cpu_us_op," +
        "p50_us,p99_us,p999_us,max_us,miss_50ms,rss_ready_MiB,rss_end_MiB,rss_high_MiB,slowest_client_ops,fastest_client_ops," +
        "client_cpu_s,client_cores,client_us_op,client_user_s,server_user_s,throttled_ms,vm_steal_pct,layout";

    readonly int[]? cpus = replicas ?? ThreadPlacement.Read("RILL_NET_CPUS", workers);
    readonly Process client = Process.GetCurrentProcess();
    long? throttled;
    (long Total, long Stolen)? guest;
    TimeSpan total, user, serverUser;
    double? stolen;

    internal void Pin(int ordinal)
    {
        if (cpus != null) ThreadPlacement.Pin(cpus[ordinal % cpus.Length]);
    }

    internal void Start()
    {
        if (Environment.GetEnvironmentVariable("RILL_TRACE_NETWORK") == "1")
            Console.Error.WriteLine($"MEASURE {string.Join(',', server.Pids)}");
        guest = RefreshLab.GuestCpu();
        throttled = RefreshLab.Throttled();
        client.Refresh();
        total = client.TotalProcessorTime;
        user = client.UserProcessorTime;
        serverUser = server.UserCpu;
    }

    internal void Stop()
    {
        serverUser = server.UserCpu - serverUser;
        client.Refresh();
        user = client.UserProcessorTime - user;
        total = client.TotalProcessorTime - total;
        throttled = RefreshLab.Throttled() - throttled;
        if (guest is { } a && RefreshLab.GuestCpu() is { } b && b.Total > a.Total && b.Stolen >= a.Stolen)
            stolen = 100.0 * (b.Stolen - a.Stolen) / (b.Total - a.Total);
    }

    internal string Columns(double seconds, long ops)
    {
        if (total <= TimeSpan.Zero || user < TimeSpan.Zero || serverUser < TimeSpan.Zero)
            throw new IOException("Invalid network CPU accounting");
        return "," + string.Join(",", total.TotalSeconds, total.TotalSeconds / seconds, total.TotalMicroseconds / ops,
            user.TotalSeconds, serverUser.TotalSeconds, throttled / 1000.0, stolen,
            server.Pids.Length > 1 ? "replicas" : cpus == null ? "shared" : "paired");
    }

    public void Dispose() => client.Dispose();
}
