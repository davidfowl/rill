int kb = int.Parse(args[0]), count = int.Parse(args[1]), started = 0;
using var go = new ManualResetEventSlim();
var all = Enumerable.Range(0, count).Select(_ => new Thread(() => go.Wait(), kb * 1024)).ToArray();
try { foreach (var t in all) { t.Start(); started++; } } catch (OutOfMemoryException) { }
go.Set();
foreach (var t in all.Take(started)) t.Join();
Console.WriteLine($"done {started}");
