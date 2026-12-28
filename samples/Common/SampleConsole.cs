using System.Diagnostics;
using System.Globalization;

namespace Rill.Samples;

// The main thread already waits for input. Take and format snapshots here,
// so a slow terminal or a blocked callback cannot stall the other workers.
internal static class SampleConsole
{
    internal static void Run<TProtocol, TState>(Server<TProtocol, TState> server)
        where TProtocol : struct, IProtocol<TState>
        where TState : struct
    {
        Console.WriteLine($"Listening on 127.0.0.1:{server.Port}. Type stats to inspect workers. Press Enter to stop.");
        while (string.Equals(Console.ReadLine(), "stats", StringComparison.OrdinalIgnoreCase))
        {
            if (server.Failure is { } fatal) throw fatal;
            var s = server.Stats;
            Console.WriteLine($"server accepted={s.Accepted} active={s.Active} rejected={s.Rejected} faults={s.Faults}");
            for (int i = 0; i < server.WorkerCount; i++)
            {
                var w = server.GetWorkerStatistics(i);
                string next = w.NextTimerTimestamp == long.MaxValue ? "-" :
                    Stopwatch.GetElapsedTime(Stopwatch.GetTimestamp(), w.NextTimerTimestamp)
                        .TotalMilliseconds.ToString("F2", CultureInfo.InvariantCulture);
                Console.WriteLine($"worker={i} runnable={w.Runnable} outstanding_io={w.OutstandingIo?.ToString() ?? "-"} " +
                    $"wake_in_ms={next} turns={w.Turns} polls={w.Polls} events={w.Events} repeats={w.Repeats} " +
                    $"arms={w.Arms} steals={w.Steals} would_block={w.WouldBlock} read_bytes={w.ReadBytes} written_bytes={w.WrittenBytes}");
            }
            // Exception messages and stacks may contain application data.
            if (server.TakeFault() is { } fault)
                Console.WriteLine($"fault={fault.Source} connection={fault.ConnectionId?.ToString() ?? "-"} " +
                    $"thread={fault.ManagedThreadId} timestamp={fault.Timestamp} type={fault.Exception.GetType().FullName}");
        }
        if (server.Failure is { } failure) throw failure;
        long faults = server.Stats.Faults;
        if (faults != 0) throw new IOException($"Connection faults {faults}");
    }
}
