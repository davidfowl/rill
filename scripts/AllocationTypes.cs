#:package Microsoft.Diagnostics.Tracing.TraceEvent@3.1.23
#:property PublishAot=false
// Sampled allocations by type from a dotnet-trace gc-verbose file. The runtime reports
// one object per 100 KB or so and charges it the bytes since the previous sample.
using Microsoft.Diagnostics.Tracing;

var bytes = new Dictionary<string, (long Bytes, int Samples)>();
using var source = new EventPipeEventSource(args[0]);
source.Clr.GCAllocationTick += e =>
{
    var old = bytes.GetValueOrDefault(e.TypeName);
    bytes[e.TypeName] = (old.Bytes + e.AllocationAmount64, old.Samples + 1);
};
source.Process();
long total = Math.Max(1, bytes.Values.Sum(v => v.Bytes));
Console.WriteLine($"total_MB={total / 1e6:F1} samples={bytes.Values.Sum(v => v.Samples)}");
foreach (var (type, value) in bytes.OrderByDescending(p => p.Value.Bytes).Take(12))
    Console.WriteLine($"{100.0 * value.Bytes / total,6:F1}%  {value.Samples,6}  {type}");
