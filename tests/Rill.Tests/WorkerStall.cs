using System.Diagnostics;
using Lab;
using Rill;
using Rill.Samples;

// Keep a real socket readable while the home thread cannot poll. A second
// worker must continue serving the same protocol. Only the manual diagnostic
// waits for a stack sample. The ordinary test uses explicit barriers.
static class WorkerStall
{
    sealed class Gate : IDisposable
    {
        internal readonly ManualResetEventSlim Entered = new(), Release = new();

        internal void BlockTimer()
        {
            Entered.Set();
            if (!Release.Wait(TimeSpan.FromSeconds(60))) throw new TimeoutException("Worker diagnostic");
        }

        public void Dispose() { Entered.Dispose(); Release.Dispose(); }
    }

    internal static void Run(bool inspect = false)
    {
        const int Updates = 32;
        using var gate = new Gate();
        using var server = new Server<WebSocketProtocol, RealtimeState>(new() { Workers = 2, MaxConnections = 2 });
        using var first = new Peer(server.Port);
        first.Upgrade();
        using var other = new Peer(server.Port);
        other.Upgrade();
        bool fired = false;
        server.ScheduleAt(0, gate.BlockTimer);
        try
        {
            if (!gate.Entered.Wait(5000)) throw new TimeoutException("Timer did not start");
            long due = Stopwatch.GetTimestamp();
            server.ScheduleAt(due, () => Volatile.Write(ref fired, true));
            var paused = server.GetWorkerStatistics(0);
            var before = server.GetWorkerStatistics(1);
            first.Update(1);
            for (int i = 0; i < Updates; i++)
            {
                other.Update(i);
                other.Verify();
            }
            var after = server.GetWorkerStatistics(1);
            var current = server.GetWorkerStatistics(0);
            if (current != paused || paused.Runnable != 0 ||
                paused.NextTimerTimestamp != due || Volatile.Read(ref fired) ||
                before.Turns >= after.Turns || before.ReadBytes >= after.ReadBytes)
                throw new IOException("Expected one stalled worker and one progressing worker");
            if (inspect)
            {
                Console.WriteLine($"worker=0 runnable={current.Runnable} turns_delta={current.Turns - paused.Turns} read_delta={current.ReadBytes - paused.ReadBytes} pending_timer={current.NextTimerTimestamp <= Stopwatch.GetTimestamp()}");
                Console.WriteLine($"worker=1 turns_delta={after.Turns - before.Turns} read_delta={after.ReadBytes - before.ReadBytes} verified={Updates}");
                Console.WriteLine($"paused pid={Environment.ProcessId} port={server.Port}");
                Console.ReadLine();
            }
        }
        finally { gate.Release.Set(); }
        first.Verify();
        if (!SpinWait.SpinUntil(() => Volatile.Read(ref fired), 5000) ||
            server.Failure != null || server.Stats.Faults != 0) throw new IOException("Worker failed to recover");
        Console.WriteLine("Stalled worker recovered, pending timer fired and WebSocket state verified");
    }
}
