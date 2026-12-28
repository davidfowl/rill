using System.Globalization;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
if (args is ["header"]) Console.WriteLine(AllocationLab.Header);
else if (args is ["matched", var matchedRun]) AllocationLab.RunMatched(int.Parse(matchedRun));
else if (args is ["workloads", var workloadRun]) AllocationLab.RunMatched(int.Parse(workloadRun), workloadCounts: true);
else if (args is ["sample", var sampleRun]) AllocationLab.Run(int.Parse(sampleRun));
else if (args is ["sample-workloads", var largeRun]) AllocationLab.Run(int.Parse(largeRun), workloadCounts: true);
else throw new ArgumentException("Expected header or a run number after matched, workloads, sample or sample-workloads");
