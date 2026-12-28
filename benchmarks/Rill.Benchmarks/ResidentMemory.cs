using System.Globalization;

// Linux page-table accounting. Keep process totals separate from attribution
// by backing file. The report contains no mapping addresses or paths.
static class ResidentMemory
{
    internal const string Header = "runtime,run,workers,connections,idle_ms,working_set_KiB,rss_KiB,pss_KiB,private_KiB,anonymous_KiB,crypto_mapping_KiB";
    internal static void Print(string name, int run, int workers, int target, int idleMs, int[] pids, long workingSet)
    {
        if (!OperatingSystem.IsLinux()) throw new PlatformNotSupportedException();
        long rss = 0, pss = 0, privateKb = 0, anonymous = 0, crypto = 0;
        bool library = false;
        // Sum RSS and PSS separately. Shared pages count once per mapping
        // in RSS, while PSS charges each process only its share.
        foreach (string line in pids.SelectMany(pid => File.ReadLines($"/proc/{pid}/smaps")))
        {
            int i = line.IndexOf(':');
            if (i < 0) continue;
            if (line.AsSpan(0, i).Contains('-'))
            {
                library = line.Contains("/libcrypto.so", StringComparison.Ordinal) ||
                    line.Contains("/libssl.so", StringComparison.Ordinal) ||
                    line.Contains("/libnettle.so", StringComparison.Ordinal);
                continue;
            }
            var metric = line.AsSpan(0, i);
            if (metric is not ("Rss" or "Pss" or "Anonymous" or "Private_Clean" or "Private_Dirty")) continue;
            long kb = long.Parse(line.AsSpan(i + 1, line.Length - i - 4), CultureInfo.InvariantCulture);
            switch (metric)
            {
                case "Rss": rss += kb; if (library) crypto += kb; break;
                case "Pss": pss += kb; break;
                case "Anonymous": anonymous += kb; break;
                default: privateKb += kb; break;
            }
        }
        if (rss <= 0 || pss <= 0 || privateKb > rss || anonymous > rss || crypto > rss)
            throw new IOException("Incomplete smaps");
        Console.WriteLine(string.Join(",", name, run, workers, target, idleMs, workingSet / 1024, rss, pss, privateKb, anonymous, crypto));
    }
}
