// Opt-in Linux diagnostics. Read /proc on the controller before starting
// the clock and after charging the final drain. Process CPU is authoritative.
// A thread that exits between the two samples contributes no delta here.
internal static class RunQueue
{
    internal readonly record struct TaskTime(long Cpu, long Delay, long Slices);

    internal static Dictionary<string, TaskTime> Capture(int pid, int isolatedCpu, bool server)
    {
        var tasks = new Dictionary<string, TaskTime>();
        foreach (string task in Directory.EnumerateDirectories($"/proc/{pid}/task"))
        {
            string status;
            string[] fields;
            try
            {
                status = File.ReadLines(task + "/status").Single(l => l.StartsWith("Cpus_allowed_list:"));
                fields = File.ReadAllText(task + "/schedstat").Split(' ', StringSplitOptions.RemoveEmptyEntries);
            }
            catch (IOException) when (!Directory.Exists(task)) { continue; }
            // The entire server, including runtime helpers, must fit on one
            // logical CPU. No thread in the client may run on that CPU.
            string list = status[(status.IndexOf(':') + 1)..].Trim();
            if (server ? list != isolatedCpu.ToString() : Contains(list, isolatedCpu))
                throw new InvalidOperationException($"Unexpected CPU assignment {list}, server={server}");
            tasks.Add(task, new(long.Parse(fields[0]), long.Parse(fields[1]), long.Parse(fields[2])));
        }
        if (tasks.Count == 0) throw new IOException("Empty task list");
        return tasks;
    }

    static bool Contains(string list, int cpu)
    {
        foreach (string range in list.Split(','))
        {
            var bounds = range.Split('-');
            if (int.Parse(bounds[0]) <= cpu && cpu <= int.Parse(bounds[^1])) return true;
        }
        return false;
    }

    internal static void Report(int pid, int cpu, bool server, Dictionary<string, TaskTime> before)
    {
        var after = Capture(pid, cpu, server);
        long running = 0, waiting = 0, slices = 0, busiest = 0, delay = 0;
        int common = 0;
        foreach (var (key, b) in after)
        {
            if (!before.TryGetValue(key, out var a)) continue;
            if (b.Cpu < a.Cpu || b.Delay < a.Delay || b.Slices < a.Slices)
                throw new IOException("Task counter moved backwards");
            ++common;
            running += b.Cpu - a.Cpu;
            waiting += b.Delay - a.Delay;
            slices += b.Slices - a.Slices;
            if (b.Cpu - a.Cpu > busiest)
            {
                busiest = b.Cpu - a.Cpu;
                delay = b.Delay - a.Delay;
            }
        }
        if (common == 0) throw new IOException("No matching tasks");
        // Some kernels export zero time values with scheduler stats disabled.
        Console.Error.WriteLine($"RUNQUEUE,{(server ? "server" : "client")},{cpu},{before.Count},{after.Count},{common},{running},{waiting},{slices},{busiest},{delay}");
    }
}
