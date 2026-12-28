using Rill;
using static System.Diagnostics.Stopwatch;

// Native AOT on Linux. Vary result count independently of the maximum
// number of events. Keep level-triggered sockets readable across calls.
static partial class PollerStudy
{
    static void Main()
    {
        if (!OperatingSystem.IsLinux() || Frequency != 1_000_000_000)
            throw new PlatformNotSupportedException();
        using var pairs = new Pairs(64);
        using var poll = Poller.Create(EpollMode.Level);
        for (int i = 0; i < 64; i++) poll.Arm(pairs.Servers[i], false, true, Key(i));
        const int Capacity = 128;
        Span<long> events = stackalloc long[Capacity];
        Span<byte> scratch = stackalloc byte[Capacity * Poller.PaddedEventBytes];
        int ready = 0;
        foreach (int active in new[] { 0, 1, 8, 64 })
        {
            while (ready < active) Check(Native.Write(pairs.Clients[ready++], [1]) == 1);
            foreach (int length in new[] { 8, 64, Capacity })
            {
                if (active > length) continue;
                var output = events[..length];
                var batch = scratch[..poll.ScratchBytes(length)];
                const int samples = 9;
                var times = new long[samples];
                int iterations = active == 64 ? 1024 : 8192;
                for (int sample = -1; sample < samples; sample++)
                {
                    events.Fill(-2);
                    long start = GetTimestamp();
                    for (int i = 0; i < iterations; i++) Check(poll.Wait(output, 0, batch) == active);
                    long ns = GetTimestamp() - start;
                    CheckBatch(events, active);
                    if (sample >= 0) times[sample] = ns;
                }
                Console.WriteLine($"{length},{active},{iterations},{string.Join(',', times)}");
                // Check the high resolution wait and the wake cookie independently.
                // A wake can be deferred when the entire output is already full.
                if (active < length)
                {
                    events.Fill(-2);
                    poll.Wake();
                    Check(poll.Wait(output, 999, batch) == active);
                    CheckBatch(events, active);
                }
            }
        }
    }

    static void CheckBatch(ReadOnlySpan<long> events, int active)
    {
        ulong seen = 0;
        for (int j = 0; j < active; j++)
        {
            int index = (int)events[j] - 1;
            Check((uint)index < active && events[j] == Key(index));
            Check((seen & (1UL << index)) == 0);
            seen |= 1UL << index;
        }
        foreach (long untouched in events[active..]) Check(untouched == -2);
    }
}
