using System.Diagnostics;
using System.Globalization;
using Rill;

// Compiled by compare-refresh.sh against each source tree. Exercise the
// public relative timer API, including the timestamp read on every call.
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
const int sessions = 4096;
var delay = TimeSpan.FromMilliseconds(int.Parse(args[0]));
var slots = new Connection[sessions];
var timers = new Timers(TimerIndex.HierarchicalWheel, Stopwatch.GetTimestamp(), ownerOnly: true);
for (int i = 0; i < sessions; i++) slots[i] = new Connection(-1, 0) { Generation = 1 };
Refresh(slots, timers, delay, 32);
var allocated = GC.GetAllocatedBytesForCurrentThread();
long start = Stopwatch.GetTimestamp();
const int rounds = 1024;
Refresh(slots, timers, delay, rounds);
long finish = Stopwatch.GetTimestamp();
long bytes = GC.GetAllocatedBytesForCurrentThread() - allocated;
for (int i = 0; i < sessions; i++)
{
    var context = new ConnectionContext(ref slots[i], i + 1, timers, 1024);
    if (!context.CancelTimer(1) || context.CancelTimer(1)) throw new InvalidOperationException("Lost or duplicate timer");
}
if (timers.Next != long.MaxValue || bytes != 0) throw new InvalidOperationException("Unexpected timer or allocation");
Console.WriteLine(string.Join(",", Stopwatch.Frequency, sessions, rounds, delay.Ticks, finish - start,
    (finish - start) * 1e9 / Stopwatch.Frequency / (sessions * rounds), bytes));

static void Refresh(Connection[] slots, Timers timers, TimeSpan delay, int rounds)
{
    for (int r = 0; r < rounds; r++)
        for (int i = 0; i < slots.Length; i++)
        {
            var context = new ConnectionContext(ref slots[i], i + 1, timers, 1024);
            context.ScheduleAfter(delay, 1);
        }
}
