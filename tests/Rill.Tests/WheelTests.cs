using Rill;
using static System.Diagnostics.Stopwatch;

static class WheelTests
{
    static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
    }

    public static void Run()
    {
        Check(Timers.EntryBytes == 40, "Connection timer grew");
        foreach (bool deferred in new[] { true, false })
        {
            foreach (bool owned in new[] { true, false })
            {
                Compare(deferred, owned);
                Burst(deferred, owned);
            }
        }
        Console.WriteLine("Wheel matched ordered deadlines through cascades, jumps, resets, cancellations and slot reuse");
    }

    static void Compare(bool deferred, bool owned)
    {
        var random = new Random(343);
        var actual = new Timers(TimerIndex.HierarchicalWheel, 0, deferred, owned);
        var heads = new int[256];
        var expected = new Dictionary<(int Slot, int Id), (long Due, int Order)>();
        int order = 0;
        long now = 0;

        void Change(int slot, int id, long due)
        {
            expected[(slot, id)] = (due, ++order);
            actual.Schedule(ref heads[slot], slot + 1, due, id);
        }

        void Drain(long until)
        {
            now = until;
            foreach (var pair in expected.Where(e => e.Value.Due <= until).OrderBy(e => e.Value).ToArray())
            {
                Check(actual.Next <= pair.Value.Due, "Missed wake");
                var (slot, id) = pair.Key;
                actual.TakeDue(until, out var tag);
                Check(tag == slot + 1 && actual.TryClaim(ref heads[slot], out int result) && result == id,
                    "Incorrect timer, sequence or lifetime");
                expected.Remove(pair.Key);
            }
            actual.TakeDue(until, out long early);
            Check(early == 0 && actual.Next > until, "Early dispatch or stuck boundary");
            if (expected.Count != 0) Check(actual.Next <= expected.Values.Min().Due, "Late wake");
        }

        for (int i = 0; i < 63; i++)
            for (int delta = -1; delta <= 1; delta++)
                Change(i, delta, (1L << i) + delta);
        for (int round = 0; round < 256; round++)
        {
            for (int i = 0; i < 512; i++)
            {
                int slot = random.Next(heads.Length), id = random.Next(4);
                if (random.Next(4) == 0)
                    Check(actual.CancelBound(ref heads[slot], id) == expected.Remove((slot, id)), "Cancel mismatch");
                else
                {
                    long due = random.Next(5) switch
                    {
                        0 => now,
                        1 => now + Frequency / 10,
                        2 => Math.Max(0, now - 1),
                        _ => now + random.NextInt64(60 * Frequency)
                    };
                    Change(slot, id, due);
                }
            }
            Drain(now + random.NextInt64(Frequency));
        }
        Change(0, 5, long.MaxValue - 1);
        Drain(long.MaxValue - 2);
        Drain(long.MaxValue - 1);
        Check(actual.Next == long.MaxValue && heads.All(x => x == 0), "Leaked entry");
    }

    static void Burst(bool deferred, bool owned)
    {
        var t = new Timers(TimerIndex.HierarchicalWheel, 0, deferred, owned);
        var heads = new int[8192];
        long due = 1L << 49;
        for (int i = 0; i < heads.Length; i++) t.Schedule(ref heads[i], i + 1, due, 1);
        int budget = 64;
        t.TakeDue(due, out long early, ref budget);
        Check(budget == 0 && early == 0 && t.Next == due, "Unbounded cascade");
        // Reschedule, withdraw and close in the middle of a partially drained bucket.
        for (int i = 0; i < heads.Length; i += 4)
        {
            t.Schedule(ref heads[i], i + 1, due + Frequency, 1);
            Check(t.CancelBound(ref heads[i + 1], 1), "Unlink while draining");
            t.CancelAll(ref heads[i + 2]);
        }
        bool called = false;
        t.Add(due - 1, () => called = true, null);
        t.TakeDue(due)!();
        Check(called, "Standalone callback held behind burst");
        for (int i = 3; i < heads.Length; i += 4)
        {
            t.TakeDue(due, out long tag);
            Check(tag == i + 1, "Wrong tie order during promotion");
            if (i == 3)
            {
                t.Schedule(ref heads[i], tag, due + 5, 1);
                Check(!t.TryClaim(ref heads[i], out _), "Replaced expired timer fired");
            }
            else Check(t.CancelBound(ref heads[i], 1), "Ready cancellation");
        }
        for (int i = 0; i < heads.Length; i++) t.CancelAll(ref heads[i]);
        Check(t.Next == long.MaxValue, "Burst left a stale wake");
        t.Schedule(ref heads[0], 1, due + Frequency, 1);
        t.Stop();
        Check(t.TakeDue(long.MaxValue, out var stale) == null && stale == 0, "Stopped wheel dispatched");
    }
}
