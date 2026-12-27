using System.Globalization;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
if (args is ["header"]) Console.WriteLine(AllocationLab.Header);
else if (args is ["matched", var matchedRun]) AllocationLab.RunMatched(int.Parse(matchedRun));
else if (args is ["sample", var sampleRun]) AllocationLab.Run(int.Parse(sampleRun));
else throw new ArgumentException("Expected header, matched <run> or sample <run>");
