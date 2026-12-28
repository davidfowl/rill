using System.Diagnostics;
using System.Diagnostics.Tracing;
using System.Runtime;
namespace Lab;

// Diagnostic only. Record every collection in the server process, the objects
// pinned when it ran and the heap sizes it left behind. RILL_GC_STUDY selects
// what provokes collections:
//   quiet    nothing. A server that allocates nothing should never collect.
//   induced  a blocking collection every 250 ms, cycling gen 0, 1, 0 and a compacting gen 2.
//   churn    a thread allocating about 32 MB/s with a ring of survivors, so the runtime
//            chooses its own collections, including background ones.
// The listener allocates only while handling a GC event.
internal sealed class GcStudy : EventListener
{
    sealed class Collection
    {
        internal int Number, Generation, Reason, Type;
        internal double StartMs, PauseUs;
        internal ulong[] Sizes = new ulong[5], Promoted = new ulong[5];
        internal long PinnedObjects, Handles;
        internal readonly Dictionary<(string Type, ulong Size), int> Pins = [];
    }

    readonly object gate = new();
    readonly List<Collection> collections = [];
    readonly DateTime origin = DateTime.UtcNow;
    readonly string work, mode;
    readonly CancellationTokenSource stop = new();
    readonly Thread? driver;
    DateTime suspended;
    long churned;

    internal static GcStudy? Start(string work)
    {
        string? mode = Environment.GetEnvironmentVariable("RILL_GC_STUDY");
        if (mode == null) return null;
        if (mode is not ("quiet" or "induced" or "churn")) throw new ArgumentException("RILL_GC_STUDY must be quiet, induced or churn");
        return new GcStudy(work, mode);
    }

    GcStudy(string work, string mode)
    {
        this.work = work;
        this.mode = mode;
        if (mode == "quiet") return;
        driver = new Thread(mode == "induced" ? Induce : Churn) { IsBackground = true, Name = "GC study" };
        driver.Start();
    }

    protected override void OnEventSourceCreated(EventSource source)
    {
        // GC keyword at verbose level includes PinObjectAtGCTime.
        if (source.Name == "Microsoft-Windows-DotNETRuntime") EnableEvents(source, EventLevel.Verbose, (EventKeywords)1);
    }

    void Induce()
    {
        int[] cycle = [0, 1, 0, 2];
        for (int i = 0; !stop.Token.WaitHandle.WaitOne(250); i++)
        {
            int generation = cycle[i % cycle.Length];
            GC.Collect(generation, GCCollectionMode.Forced, blocking: true, compacting: generation == 2);
        }
    }

    void Churn()
    {
        // 32 KiB every millisecond. One array in eight replaces a survivor,
        // so some of them age into gen 1 and gen 2 before they die.
        var survivors = new byte[4096][];
        var clock = Stopwatch.StartNew();
        long owed = 0;
        for (int i = 0; !stop.IsCancellationRequested; i++)
        {
            owed = clock.ElapsedMilliseconds * 32 - churned / 1024;
            if (owed <= 0) { Thread.Sleep(1); continue; }
            var block = new byte[1000];
            churned += 1024;
            if (i % 8 == 0) survivors[i / 8 % survivors.Length] = block;
        }
        GC.KeepAlive(survivors);
    }

    protected override void OnEventWritten(EventWrittenEventArgs e)
    {
        if (e.EventName is not { } name || e.Payload is not { } payload || e.PayloadNames is not { } names) return;
        object? Field(string key)
        {
            int index = names.IndexOf(key);
            return index < 0 ? null : payload[index];
        }
        lock (gate)
        {
            var current = collections.Count == 0 ? null : collections[^1];
            if (name.StartsWith("GCStart"))
                collections.Add(new()
                {
                    Number = Convert.ToInt32(Field("Count")), Generation = Convert.ToInt32(Field("Depth")),
                    Reason = Convert.ToInt32(Field("Reason")), Type = Convert.ToInt32(Field("Type")),
                    StartMs = (e.TimeStamp - origin).TotalMilliseconds
                });
            else if (name.StartsWith("GCSuspendEEBegin")) suspended = e.TimeStamp;
            else if (name.StartsWith("GCRestartEEEnd") && current != null && suspended != default)
            {
                // A background collection suspends more than once. Add each stop.
                current.PauseUs += (e.TimeStamp - suspended).TotalMicroseconds;
                suspended = default;
            }
            else if (name.StartsWith("GCHeapStats") && current != null)
            {
                for (int g = 0; g < 5; g++)
                {
                    current.Sizes[g] = Convert.ToUInt64(Field("GenerationSize" + g) ?? 0UL);
                    current.Promoted[g] = Convert.ToUInt64(Field("TotalPromotedSize" + g) ?? 0UL);
                }
                current.PinnedObjects = Convert.ToInt64(Field("PinnedObjectCount"));
                current.Handles = Convert.ToInt64(Field("GCHandleCount"));
            }
            else if (name.StartsWith("PinObjectAtGCTime") && current != null)
            {
                var key = (Convert.ToString(Field("TypeName")) ?? "?", Convert.ToUInt64(Field("ObjectSize")));
                current.Pins[key] = current.Pins.GetValueOrDefault(key) + 1;
            }
        }
    }

    // Call before disposing the server so its registrations are still counted.
    internal void Report(long registered, int connections)
    {
        stop.Cancel();
        driver?.Join();
        var info = GC.GetGCMemoryInfo(GCKind.Any);
        var poh = info.GenerationInfo.Length > 4 ? info.GenerationInfo[4] : default;
        lock (gate)
        {
            string prefix = $"{work},{mode}";
            Console.Error.WriteLine($"GCMEM,{prefix},{collections.Count},{GC.CollectionCount(0)},{GC.CollectionCount(1)},{GC.CollectionCount(2)}," +
                $"{GC.GetTotalPauseDuration().TotalMicroseconds:F0},{poh.SizeAfterBytes},{poh.FragmentationAfterBytes},{info.PinnedObjectsCount}," +
                $"{registered},{connections},{churned},{GCSettings.IsServerGC},{GCSettings.LatencyMode}");
            foreach (var c in collections)
            {
                Console.Error.WriteLine($"GCLOG,{prefix},{c.Number},{c.Generation},{c.Reason},{c.Type},{c.StartMs:F1},{c.PauseUs:F0}," +
                    $"{string.Join(',', c.Sizes)},{string.Join(',', c.Promoted)},{c.PinnedObjects},{c.Handles}");
                foreach (var (key, count) in c.Pins.OrderByDescending(p => p.Value))
                    Console.Error.WriteLine($"GCPIN,{prefix},{c.Number},{key.Type},{key.Size},{count}");
            }
        }
    }
}
