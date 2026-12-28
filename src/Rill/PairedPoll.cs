#if RILL_POLL_PAIR
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("RillAot")]

namespace Rill;

public sealed partial class Server<TProtocol, TState>
    where TProtocol : struct, IProtocol<TState>
    where TState : struct
{
    // Client senders are parked at both boundaries, including the tail.
    // Read counters without allocating here. Format after the final sample.
    readonly record struct Counts(long Turns, long Polls, long Events, long Repeats,
        long Blocks, long Calls, long Forwarded, long Merged, long Sleeps, long Input, long Output);
    Counts start, end;
    internal void PollSnapshot(int point)
    {
        if (point is not (4 or 5)) return;
        long turns = 0, polls = 0, events = 0, repeats = 0, blocks = 0, read = 0, written = 0;
        foreach (var s in shards)
        {
            turns += Volatile.Read(ref s.Turns);
            polls += Volatile.Read(ref s.Polls);
            events += Volatile.Read(ref s.Events);
            repeats += Volatile.Read(ref s.Repeats);
            blocks += Volatile.Read(ref s.Blocks);
            read += Volatile.Read(ref s.ReadBytes);
            written += Volatile.Read(ref s.WrittenBytes);
        }
        var counts = new Counts(turns, polls, events, repeats, blocks, pair?.Calls ?? polls,
            pair?.Forwarded ?? 0, pair?.Merged ?? 0, pair?.Sleeps ?? 0, read, written);
        if (point == 4) start = counts;
        else end = counts;
    }

    void ReportPollTrial()
    {
        if (config.PollTrial is not { } label || end.Turns == 0) return;
        Console.Error.WriteLine(string.Join(",", "POLLPAIR", label, end.Turns - start.Turns,
            end.Polls - start.Polls, end.Events - start.Events, end.Repeats - start.Repeats,
            end.Blocks - start.Blocks, end.Calls - start.Calls, end.Forwarded - start.Forwarded,
            end.Merged - start.Merged, end.Sleeps - start.Sleeps, end.Input - start.Input, end.Output - start.Output));
    }
}

// Linux experiment. Either worker can collect readiness. Only the home worker
// touches the connection, its protocol, its runnable queue and its timers.
internal sealed class PairedPoll : IDisposable
{
    internal const long Terminal = 1L << 30;
    const long Other = 1L << 31;
    const long SlotMask = Terminal - 1;
    readonly object gate = new();
    readonly Endpoint[] workers;
    readonly Poller native;
    Endpoint? driver;
    internal long Calls, Forwarded, Merged, Sleeps;

    internal PairedPoll(int capacity, EpollMode mode, bool precise, bool shortReads)
    {
        workers = [new(this, 0, capacity), new(this, 1, capacity)];
        native = Poller.Trial(mode, precise, shortReads);
    }

    internal Poller For(int index) => workers[index];
    public void Dispose() => native.Dispose();

    // At most one pending entry per slot. The sole poller publishes batches
    // in order. A new generation supersedes an undelivered old cookie.
    internal sealed class Inbox(int capacity)
    {
        readonly long[] pending = new long[capacity];
        readonly int[] order = new int[capacity];
        int head, tail, count;
        internal bool Empty => count == 0;

        internal bool Offer(long tag)
        {
            int key = (int)(tag & SlotMask) - 1;
            long old = pending[key];
            if (old != 0)
            {
                pending[key] = (old & ~Terminal) == (tag & ~Terminal) ? old | tag : tag;
                return false;
            }
            pending[key] = tag;
            order[tail] = key;
            if (++tail == order.Length) tail = 0;
            count++;
            return true;
        }

        internal int Take(Span<long> destination)
        {
            int n = Math.Min(count, destination.Length);
            for (int i = 0; i < n; i++)
            {
                int key = order[head];
                if (++head == order.Length) head = 0;
                destination[i] = pending[key];
                pending[key] = 0;
            }
            count -= n;
            return n;
        }
    }

    sealed class Endpoint(PairedPoll pair, int index, int capacity) : Poller
    {
        readonly Inbox inbox = new(capacity);
        readonly long owner = index == 0 ? 0 : Other;
        bool interrupt;
        internal override bool Edge => pair.native.Edge;
        internal override bool Persistent => true;
        internal override void Arm(nint fd, bool write, bool first, long key) =>
            pair.native.Arm(fd, write, first, key | owner);
        internal override void Disarm(nint fd, bool write) => pair.native.Disarm(fd, write);
        public override void Dispose() { } // Shared poller outlives both threads.

        internal override void Wake()
        {
            lock (pair.gate)
            {
                if (pair.driver == this) pair.native.Wake();
                else
                {
                    interrupt = true;
                    Monitor.PulseAll(pair.gate);
                }
            }
        }

        internal override int ScratchBytes(int capacity) => pair.native.ScratchBytes(capacity);
        internal override int Wait(Span<long> output, int timeoutUs, Span<byte> scratch)
        {
            lock (pair.gate)
            {
                if (!interrupt && inbox.Empty && pair.driver != null && timeoutUs > 0)
                {
                    pair.Sleeps++;
                    Monitor.Wait(pair.gate, Ms(timeoutUs));
                    // Return to check admissions, the deadline and stop flag.
                    // A wake can be a handoff even without a socket event.
                    interrupt = false;
                    return inbox.Take(output);
                }
                if (interrupt || !inbox.Empty || pair.driver != null)
                {
                    interrupt = false;
                    return inbox.Take(output);
                }
                pair.driver = this;
                pair.Calls++;
            }

            // Never hold the gate while in the kernel or running callbacks.
            int n;
            try { n = pair.native.Wait(output, timeoutUs, scratch); }
            catch
            {
                lock (pair.gate)
                {
                    pair.driver = null;
                    Monitor.PulseAll(pair.gate);
                }
                throw;
            }
            lock (pair.gate)
            {
                int written = 0;
                var peer = pair.workers[1 - index];
                pair.driver = null;
                for (int i = 0; i < n; i++)
                {
                    long item = output[i];
                    long tag = item & ~Other;
                    if ((item & Other) == owner) output[written++] = tag;
                    else
                    {
                        pair.Forwarded++;
                        if (!peer.inbox.Offer(tag)) pair.Merged++;
                    }
                }
                Monitor.PulseAll(pair.gate);
                return written;
            }
        }
    }
}
#endif
