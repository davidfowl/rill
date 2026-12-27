using System.Buffers;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace Rill;

public sealed partial class Server<TProtocol, TState>
    where TProtocol : struct, IProtocol<TState>
    where TState : struct
{
    enum Outcome { Read, Write, Runnable, Paused, Closed }
    sealed partial class Shard
    {
        readonly Server<TProtocol, TState> server;
        readonly Options config;
        readonly int index;
        internal readonly Poller Poll;
        internal readonly Thread Thread;
        internal long Events, Repeats;
        internal long Turns, Polls, Arms, Steals, Blocks, ReadBytes, WrittenBytes;
        readonly bool canSteal, adaptive;
        readonly object gate = new();
        int first, last;
        byte[]? spare;
        internal readonly Timers Timers;
        readonly ConcurrentQueue<int>? admissions;
        int count;

        internal Shard(Server<TProtocol, TState> server, int index)
        {
            this.server = server;
            config = server.config;
            Poll = config.UseIoUring ? new PollRing(config.MaxConnections) : Poller.Create(
                config.Policy == Scheduling.Balanced ? config.BalancedPoll : EpollMode.OneShot, config.PreciseTimers);
            this.index = index;
            if (Protocols) admissions = new();
            canSteal = config.Policy == Scheduling.Steal;
            adaptive = canSteal || config.Policy == Scheduling.Adaptive;
            Thread = new Thread(Loop) { IsBackground = true, Name = $"Rill {index}" };
            Timers = new Timers(Poll, Thread, config.ConnectionTimers, ownerOnly: !canSteal);
        }

        // Open on a worker even if the client is waiting for a greeting.
        internal void Admit(int id)
        {
            admissions!.Enqueue(id);
            Poll.Wake();
        }

        internal void RemoveOwned(int id)
        {
            lock (gate) server.live.Remove(id);
        }

        void Notify(long tag, bool timer)
        {
            if (canSteal) { lock (gate) NotifyOwned(tag, timer); }
            else NotifyOwned(tag, timer);
        }

        void NotifyOwned(long tag, bool timer)
        {
            ref var c = ref server.live.Resolve(tag);
            if (Unsafe.IsNullRef(ref c)) return;
            int id = (int)tag;
            // A stolen turn may still be executing. Only the dispatch byte is
            // shared with that owner, and both sides update it under the home gate.
            if (c.Dispatch is Dispatch.Owned or Dispatch.Repeat)
            {
                c.Dispatch = Dispatch.Repeat;
                return;
            }
            if (timer) c.TimerReady = true;
            if (!Poll.Persistent && c.Armed)
            {
                // An I/O event consumes one-shot interest. A timer must revoke it
                // before the runnable slot can move to a different worker.
                if (timer) Disarm(ref c);
                else c.Armed = false;
            }
            if (!Append(id, ref c) && !timer) Repeats++;
        }

        void Disarm(ref Connection c)
        {
            Poll.Disarm(c.Fd, c.WatchingWrite);
            c.Armed = c.Registered = false;
        }

        void Publish(int id, ref Connection c, Outcome result)
        {
            if (canSteal) { lock (gate) PublishOwned(id, ref c, result); }
            else PublishOwned(id, ref c, result);
        }

        void PublishOwned(int id, ref Connection c, Outcome result)
        {
            if (c.Dispatch == Dispatch.Repeat) c.TimerReady = true;
            if (c.TimerReady && !c.Closing) result = Outcome.Runnable;
            c.Dispatch = Dispatch.Idle;
            if (result == Outcome.Runnable) { Append(id, ref c); return; }
            if (result == Outcome.Paused)
            {
                if (c.Armed) Disarm(ref c);
                return;
            }
            bool write = result == Outcome.Write;
            if (c.Armed && write == c.WatchingWrite) return;
            if (c.Registered) Arms++;
            Poll.Arm(c.Fd, write, !c.Registered, c.Tag(id));
            c.Registered = c.Armed = true;
            c.WatchingWrite = write;
        }

        // Intrusive FIFO. Only the optional stealing policy needs synchronization.
        void Push(int id)
        {
            if (canSteal) { lock (gate) Append(id); }
            else Append(id);
        }
        void Append(int id) => Append(id, ref server.live.At(id));

        bool Append(int id, ref Connection c)
        {
            if (c.Dispatch == Dispatch.Queued) return false; // Level-triggered events can repeat before the next turn.
            c.Dispatch = Dispatch.Queued;
            if (last == 0) first = id;
            else server.live.At(last).Next = id;
            last = id;
            count++;
            return true;
        }
        int Pop(bool steal = false)
        {
            if (!canSteal) return Take();
            lock (gate) return steal && count < 2 ? 0 : Take();
        }
        int Take()
        {
            int id = first;
            if (id == 0) return 0;
            ref var c = ref server.live.At(id);
            first = c.Next;
            if (first == 0) last = 0;
            c.Next = 0;
            c.Dispatch = Protocols && canSteal ? Dispatch.Owned : Dispatch.Idle;
            count--;
            return id;
        }

        // The balanced, level-triggered owner can keep an entire poll result
        // ahead of its normal FIFO. Mark queued now so a concurrent expiry
        // is delivered on the same turn. No slot links or extra storage.
        int QueueReady(Span<long> events)
        {
            int ready = 0;
            foreach (long tag in events)
            {
                ref var c = ref server.live.Resolve(tag);
                if (Unsafe.IsNullRef(ref c)) continue;
                if (c.Dispatch == Dispatch.Queued) { Repeats++; continue; }
                c.Dispatch = Dispatch.Queued;
                events[ready++] = (int)tag;
            }
            count += ready;
            return ready;
        }

        void RunTimers()
        {
            int promotions = 64;
            // Cap bursts, including zero-delay self-rescheduling, so I/O still progresses.
            for (int i = 0; i < 16 && !server.stopping; i++)
            {
                var callback = Timers.TakeDue(Stopwatch.GetTimestamp(), out long tag, ref promotions);
                if (tag != 0) { Notify(tag, true); continue; }
                if (callback == null) return;
                try { callback(); }
                catch { Interlocked.Increment(ref server.faults); }
            }
        }

        void Loop()
        {
            Span<long> events = stackalloc long[config.PollBatch];
            bool finishBatch = config.FinishReadyBatch && config.Policy == Scheduling.Balanced &&
                Poll.Persistent && !Poll.Edge;
            int interval = 8, turns = 0, next = 0, ready = 0;
#if RILL_IDLE_PROBES
            int remaining = 0;
#endif
            try
            {
                while (!server.stopping)
                {
                    if (Protocols && !admissions!.IsEmpty)
                    {
                        for (int i = 0; i < 64 && admissions.TryDequeue(out int opened); i++) Push(opened);
                    }
                    long deadline = Timers.Next;
                    if (deadline != long.MaxValue && deadline <= Stopwatch.GetTimestamp()) RunTimers();
                    bool empty = Volatile.Read(ref count) == 0;
                    if (next == ready && (empty || turns >= interval))
                    {
                        Polls++;
#if RILL_IDLE_PROBES
                        // Only an actual turn restores the budget. Return to the top
                        // after a miss so timers and admissions still make progress.
                        if (empty && remaining > 0)
                        {
                            remaining--;
                            empty = false;
                        }
#endif
                        int n = Poll.Wait(events, empty ? Timers.Timeout(canSteal ? 2000 : 25000) : 0);
                        Events += n;
                        turns = 0;
                        // Level-triggered readiness persists until the socket is
                        // serviced. Give the returned batch a turn before polling
                        // again. A timer and new admissions are checked every turn.
                        if (finishBatch) interval = Math.Max(8, n);
                        else if (adaptive) interval = n == 0 ? Math.Min(interval * 2, 32) : Math.Max(2, interval / 2);
                        if (Protocols && finishBatch && empty)
                        {
                            next = 0;
                            ready = QueueReady(events[..n]);
                        }
                        else for (int i = 0; i < n; i++)
                        {
                            if (Protocols) Notify(events[i], false);
                            else if (server.live.IsCurrent(events[i])) Push((int)events[i]);
                        }
                    }
                    bool fromBatch = next < ready;
                    int id = fromBatch ? (int)events[next++] : Pop();
                    if (id == 0 && canSteal)
                    {
                        for (int j = 1; j < config.Workers; j++)
                        {
                            id = server.shards[(index + j) % config.Workers].Pop(true);
                            if (id != 0) { Steals++; break; }
                        }
                    }
                    if (id == 0) continue;
                    ref var entry = ref server.live.Entry(id);
                    ref var c = ref entry.Transport;
                    if (fromBatch)
                    {
                        c.Dispatch = Dispatch.Idle;
                        count--;
                    }
#if RILL_IDLE_PROBES
                    remaining = config.IdleProbes;
#endif
                    Turns++;
                    turns++;
                    Outcome status;
                    var home = canSteal ? server.shards[c.Home] : this;
                    try { status = Service(ref c, ref entry.ProtocolState, id, home); }
                    catch { Interlocked.Increment(ref server.faults); status = Outcome.Closed; }
                    if (status == Outcome.Closed) { server.Drop(id); continue; }
                    if (c.Start == c.End)
                    {
                        if (spare == null && c.Input is { Length: <= 4096 }) { spare = c.Input; c.Input = null; }
                        c.Release();
                    }
                    // Publication must be last: the slot may be serviced and reused immediately.
                    if (Protocols) { home.Publish(id, ref c, status); continue; }
                    if (status == Outcome.Runnable) home.Push(id);
                    else
                    {
                        bool write = status == Outcome.Write;
                        if (Poll.Persistent && write == c.WatchingWrite) continue;
                        c.WatchingWrite = write;
                        Arms++;
                        home.Poll.Arm(c.Fd, write, false, c.Tag(id));
                    }
                }
            }
            catch (Exception ex) { server.Fail(ex); }
            finally { if (spare != null) { ArrayPool<byte>.Shared.Return(spare); spare = null; } }
        }
    }
}
