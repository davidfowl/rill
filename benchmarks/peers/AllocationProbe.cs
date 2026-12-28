using System.Globalization;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
if (args is ["header"]) Console.WriteLine(AllocationLab.Header);
#if RILL_WORKER_SNAPSHOTS
else if (args is ["idle"])
{
    if (!System.Runtime.GCSettings.IsServerGC) throw new InvalidOperationException("Expected Server GC");
    Console.WriteLine("run,worker,snapshots,nonzero,bytes,control_B");
    for (int run = 1; run <= 24; run++)
    {
        using var server = new Rill.Server<MatchedProtocol, MatchedState>(new Rill.Options {
            Workers = 2, MaxConnections = 24, ConnectionTimers = Rill.TimerIndex.HierarchicalWheel, FinishReadyBatch = true });
        for (int worker = 0; worker < 2; worker++)
        {
            long start = server.SampleWorker(worker, false);
            long last = server.SampleWorker(worker, true);
            long control = last - start;
            start = last;
            int nonzero = 0;
            for (int i = 0; i < 128; i++)
            {
                long next = server.SampleWorker(worker, false);
                if (next < last) throw new InvalidOperationException("Allocation counter moved backwards");
                if (next > last) nonzero++;
                last = next;
            }
            Console.WriteLine($"{run},{worker},128,{nonzero},{last-start},{control}");
        }
        if (server.Stats.Accepted != 0 || server.Failure != null || server.Stats.Faults != 0)
            throw new InvalidOperationException("Invalid idle control");
    }
}
#endif
else if (args is ["matched", var matchedRun]) AllocationLab.RunMatched(int.Parse(matchedRun));
else if (args is ["workloads", var workloadRun]) AllocationLab.RunMatched(int.Parse(workloadRun), workloadCounts: true);
else if (args is ["sample", var sampleRun]) AllocationLab.Run(int.Parse(sampleRun));
else if (args is ["sample-workloads", var largeRun]) AllocationLab.Run(int.Parse(largeRun), workloadCounts: true);
else throw new ArgumentException("Expected header or a run number after matched, workloads, sample or sample-workloads");
