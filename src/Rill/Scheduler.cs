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
#if RILL_WORKER_SNAPSHOTS
    // Native AOT allocation diagnostic only. One control thread requests a
    // reading between turns without posting a timer or taking its lock.
    internal long SampleWorker(int index, bool control)
    {
        var worker = shards[index];
        Volatile.Write(ref worker.SampleBytes, -1);
        Volatile.Write(ref worker.SampleRequest, control ? 2 : 1);
        worker.Poll.Wake();
        if (!SpinWait.SpinUntil(() => Volatile.Read(ref worker.SampleBytes) >= 0, TimeSpan.FromSeconds(10)))
            throw new TimeoutException("Worker allocation snapshot");
        return Volatile.Read(ref worker.SampleBytes);
    }
#endif
    sealed partial class Shard
    {
        // Fairness budgets per pass of Loop, independent of connection
        // capacity. Leave time for I/O during admission and expiry bursts.
        const int AdmissionsPerPass = 64;
        const int DueTimersPerPass = 16;
        const int WheelPromotionsPerPass = 64;

        // Poll cadence counts runnable turns, not elapsed time. An empty
        // queue always polls immediately. Adaptive backs off after misses.
        const int DefaultPollIntervalTurns = 8;
        const int MinAdaptiveIntervalTurns = 2;
        const int MaxAdaptiveIntervalTurns = 32;
        const int StealRecheckUs = 2_000; // Bound the wait before looking for peer work.
#if RILL_WORKER_SNAPSHOTS
        internal int SampleRequest;
        internal long SampleBytes;

        [MethodImpl(MethodImplOptions.NoInlining)]
        void RecordSample(int request)
        {
            if (request == 2) GC.KeepAlive(new byte[4096]);
            SampleRequest = 0;
            Volatile.Write(ref SampleBytes, GC.GetAllocatedBytesForCurrentThread());
        }
#endif
        readonly Server<TProtocol, TState> server;
        readonly Options config;
        readonly int index;
        internal readonly Poller Poll;
        internal readonly CompletionPoller? Completion;
        internal readonly Thread Thread;
        internal long Events, Repeats;
        internal long Turns, Polls, Arms, Steals, Blocks, ReadBytes, WrittenBytes;
        readonly bool canSteal, adaptive, lazyPause;
        readonly object gate = new();
        // The linked part of the FIFO. count also includes ready events
        // kept at its front in the owner's poll buffer.
        int first, last;
        byte[]? spare;
        internal readonly Timers Timers;
        // New slots carry a plain index. A requested wake carries the full tag,
        // whose generation is never zero.
        readonly ConcurrentQueue<long>? admissions;
        int count;

        internal WorkerStatistics Sample() => new(Volatile.Read(ref count), Completion?.Outstanding, Timers.Next,
            Volatile.Read(ref Turns), Volatile.Read(ref Polls), Volatile.Read(ref Events), Volatile.Read(ref Repeats),
            Volatile.Read(ref Arms), Volatile.Read(ref Steals), Volatile.Read(ref Blocks),
            Volatile.Read(ref ReadBytes), Volatile.Read(ref WrittenBytes));

        internal Shard(Server<TProtocol, TState> server, int index)
        {
            this.server = server;
            config = server.config;
#if RILL_POLL_PAIR
            if (config.PollTrial != null)
                Poll = server.pair?.For(index) ?? Poller.Trial(config.BalancedPoll, config.PreciseTimers, server.shortReads);
            else
#endif
            Poll = config.UseIoUring ? new UringPoll(server.completions!, config.MaxConnections, config.BatchRingReceives) :
                config.UseRio ? new RioPoll(server.completions!, config.MaxConnections, config.RioReceiveBytes,
                    config.RioBulkSendBytes, config.RioWarmSends, config.RioCloseDelayMs) :
                config.UseIocp ? new IocpPoll(server.completions!, config.PostOnlyIocp) : Poller.Create(
                config.Policy == Scheduling.Balanced ? config.BalancedPoll : EpollMode.OneShot, config.PreciseTimers);
            Completion = Poll as CompletionPoller;
            this.index = index;
            if (Protocols || Completion != null) admissions = new();
            canSteal = config.Policy == Scheduling.Steal;
            adaptive = canSteal || config.Policy == Scheduling.Adaptive;
            Thread = new Thread(Loop) { IsBackground = true, Name = $"Rill {index}" };
            // Level-triggered interest repeats until the input is read, so an event
            // ignored during a pause is reported again. An edge would be lost, and
            // one-shot interest is already spent when the pause begins.
            lazyPause = config.LazyPause && Poll.Persistent && !Poll.Edge;
            Timers = new Timers(Poll, Thread, config.ConnectionTimers, ownerOnly: !canSteal) { Wakes = admissions, Table = server.live };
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

#if RILL_POLL_PAIR
        // The private prefix and linked queue must agree on terminal
        // events. Strip the control bit before checking the generation.
        // A duplicate can carry the first FIN, even for a queued slot.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        Span<Slot> ResolveTrial(ref long tag, out bool terminal)
        {
            terminal = server.shortReads && (tag & PairedPoll.Terminal) != 0;
            if (terminal) tag &= ~PairedPoll.Terminal;
            return server.live.Resolve(tag);
        }
#endif

        void NotifyWake(long tag)
        {
            if (canSteal) { lock (gate) NotifyOwned(tag, true, true); }
            else NotifyOwned(tag, true, true);
        }

        // A requested wake follows the timer path. Both must revoke one-shot
        // interest before the slot becomes runnable.
        void NotifyOwned(long tag, bool timer, bool wake = false)
        {
#if RILL_POLL_PAIR
            var slot = ResolveTrial(ref tag, out bool terminal);
#else
            var slot = server.live.Resolve(tag);
#endif
            if (slot.IsEmpty) return;
            ref var c = ref slot[0].Transport;
#if RILL_POLL_PAIR
            if (server.pair != null && !timer && (c.Home != index || !c.Armed)) return;
            if (terminal) c.RequireDrain = true;
#endif
            int id = (int)tag;
            // A stolen turn may still be executing. Only the dispatch byte is
            // shared with that owner, and both sides update it under the home gate.
            // Keep a plain wake distinct. TimerReady also ends a graceful close.
            if (c.Dispatch >= Dispatch.Owned)
            {
                if (!wake) c.Dispatch = Dispatch.Repeat;
                else if (c.Dispatch == Dispatch.Owned) c.Dispatch = Dispatch.RepeatWake;
                return;
            }
            if (!timer && lazyPause && IgnoreWhilePaused(ref c)) return;
            if (wake) c.Woken = true;
            else if (timer) c.TimerReady = true;
            if (!Poll.Persistent && c.Armed)
            {
                // An I/O event consumes one-shot interest. A timer must revoke it
                // before the runnable slot can move to a different worker.
                if (timer) Disarm(ref c);
                else c.Armed = false;
            }
            if (!Append(id, ref c) && !timer) Repeats++;
        }

        // There is nothing to do for this event until reads resume, which arms
        // interest again and reports data that is still waiting.
        bool IgnoreWhilePaused(ref Connection c)
        {
            if (!c.Paused || c.Closing || !c.Armed || c.WatchingWrite || c.Dispatch != Dispatch.Idle || !c.Pending.IsEmpty) return false;
            Disarm(ref c);
            return true;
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

        internal bool FinishClose(int id, ref Connection c)
        {
            // Serialize the transition to waiting for the last completion
            // with Notify on the home thread, including a stolen close.
            lock (gate)
            {
                if (Completion!.Retire(id, c.Fd)) return true;
                c.Pending = default;
                c.Closing = true;
                c.Abortive = true;
                c.Dispatch = Dispatch.Idle;
                return false;
            }
        }

        void PublishOwned(int id, ref Connection c, Outcome result)
        {
            if (c.Dispatch >= Dispatch.RepeatWake && Protocols)
            {
                // A wake may have merged into a repeated timer or I/O event.
                c.Woken = true;
                if (c.Dispatch == Dispatch.Repeat) c.TimerReady = true;
            }
            if (c.Notified && !c.Closing) result = Outcome.Runnable;
            c.Dispatch = Dispatch.Idle;
            if (result == Outcome.Runnable) { Append(id, ref c); return; }
            if (result == Outcome.Paused)
            {
                if (c.Armed && (c.WatchingWrite || !lazyPause)) Disarm(ref c);
                return;
            }
            bool write = result == Outcome.Write;
            if (Completion != null)
            {
                Arms++;
                if (Completion.Start(id, ref c, write, config.MaxInputBytes)) Append(id, ref c);
                return;
            }
            if (c.Armed && write == c.WatchingWrite) return;
            if (c.Registered) Arms++;
            try { Poll.Arm(c.Fd, write, !c.Registered, c.Tag(id)); }
            catch (System.ComponentModel.Win32Exception ex) when (!server.stopping)
            {
                // The kernel refused interest for this socket, for example for
                // lack of memory. Close this connection and keep the worker.
                server.RecordFault(FaultSource.Turn, ex, c.Tag(id));
                c.Pending = default;
                c.Closing = true;
                c.Abortive = true;
                Append(id, ref c);
                return;
            }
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

        // A private persistent poller leaves interest armed. When its
        // owner has no older work, the returned span can hold the front
        // of the FIFO. Compact in place, keeping the first live occurrence.
        // Mark slots before running callbacks so a timer can merge into
        // an upcoming turn. Later admissions and yields use the linked tail.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        Span<long> ReadyPrefix(Span<long> tags)
        {
            int n = 0;
            foreach (long cookie in tags)
            {
                long tag = cookie;
#if RILL_POLL_PAIR
                var slot = ResolveTrial(ref tag, out bool terminal);
#else
                var slot = server.live.Resolve(tag);
#endif
                if (slot.IsEmpty) continue;
                ref var c = ref slot[0].Transport;
#if RILL_POLL_PAIR
                if (terminal) c.RequireDrain = true;
#endif
                if (c.Dispatch == Dispatch.Queued) { Repeats++; continue; }
                if (lazyPause && IgnoreWhilePaused(ref c)) continue;
                c.Dispatch = Dispatch.Queued;
                tags[n++] = (int)tag;
            }
            count = n;
            return tags[..n];
        }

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

        int PopShared(bool steal = false)
        {
            lock (gate)
            {
                int id = first;
                if (id == 0 || (steal && count < 2)) return 0;
                UnlinkFirst(ref server.live.At(id));
                return id;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void UnlinkFirst(ref Connection c)
        {
            first = c.Next;
            if (first == 0) last = 0;
            c.Next = 0;
            c.Dispatch = (Protocols || Completion != null) && canSteal ? Dispatch.Owned : Dispatch.Idle;
            count--;
        }

        void RunTimers()
        {
            int promotions = WheelPromotionsPerPass;
            // Cap bursts, including zero-delay self-rescheduling, so I/O still progresses.
            for (int i = 0; i < DueTimersPerPass && !server.stopping; i++)
            {
                var callback = Timers.TakeDue(Stopwatch.GetTimestamp(), out long tag, ref promotions);
                if (tag != 0) { Notify(tag, true); continue; }
                if (callback == null) return;
                try { callback(); }
                catch (Exception ex) { server.RecordFault(FaultSource.StandaloneTimer, ex); }
            }
        }

        void Loop()
        {
            // Reserve once at a compile-time bound. Only the active slice sets
            // the kernel return limit and the size of the ready prefix.
            const int Capacity = Options.MaxEventsPerPoll;
            Span<long> tags = stackalloc long[Capacity];
            var events = tags[..config.PollBatch];
            Span<byte> scratch = OperatingSystem.IsWindows() || config.UseIoUring ? [] :
                OperatingSystem.IsMacOS() ? stackalloc byte[Capacity * Poller.MaxEventBytes] :
                Poller.PackedEpoll ? stackalloc byte[Capacity * Poller.PackedEventBytes] :
                stackalloc byte[Capacity * Poller.PaddedEventBytes];
            bool finishBatch = config.FinishReadyBatch && config.Policy == Scheduling.Balanced &&
                Poll.Persistent && !Poll.Edge;
            bool usePrefix = Protocols && finishBatch;
            scoped Span<long> ready = [];
#if RILL_POLL_PAIR
            if (server.pair != null) usePrefix = false;
            if (config.PollTrial != null) finishBatch = config.FinishReadyBatch;
            if (config.PollTrial is "edge-prefix" or "short-prefix") usePrefix = true;
#endif
            int interval = DefaultPollIntervalTurns, turns = 0;
            int maxWaitUs = canSteal ? StealRecheckUs : Completion != null ? Timers.MaxWaitUs : IdleWaitUs;
#if RILL_IDLE_PROBES
            int remaining = 0;
#endif
            try
            {
                while (!server.stopping)
                {
#if RILL_WORKER_SNAPSHOTS
                    int request = Volatile.Read(ref SampleRequest);
                    if (request != 0) RecordSample(request);
#endif
                    if ((Protocols || Completion != null) && !admissions!.IsEmpty)
                    {
                        for (int i = 0; i < AdmissionsPerPass && admissions.TryDequeue(out long tag); i++)
                        {
                            if (tag >> 32 == 0) Push((int)tag);
                            else NotifyWake(tag);
                        }
                    }
                    long deadline = Timers.Next;
                    if (deadline != long.MaxValue && deadline <= Stopwatch.GetTimestamp()) RunTimers();
                    bool empty = Volatile.Read(ref count) == 0;
                    if (ready.IsEmpty && (empty || turns >= interval))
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
                        // A full pass of stale wakes leaves no runnable slot and may
                        // already have consumed the signal for the rest of the queue.
                        bool sleep = empty && admissions is not { IsEmpty: false };
                        int n = Poll.Wait(events, sleep ? Timers.Timeout(maxWaitUs) : 0, scratch);
                        Events += n;
                        turns = 0;
                        // Level-triggered readiness persists until the socket is
                        // serviced. Give the returned batch a turn before polling
                        // again. A timer and new admissions are checked every turn.
                        if (finishBatch) interval = Math.Max(DefaultPollIntervalTurns, n);
                        else if (adaptive) interval = n == 0
                            ? Math.Min(interval * 2, MaxAdaptiveIntervalTurns)
                            : Math.Max(MinAdaptiveIntervalTurns, interval / 2);
                        if (usePrefix && empty)
                            ready = ReadyPrefix(events[..n]);
                        else for (int i = 0; i < n; i++)
                        {
                            if (Protocols || Completion != null) Notify(events[i], false);
                            else if (server.live.IsCurrent(events[i])) Push((int)events[i]);
                        }
                    }
                    // Only a stealable queue can change between reading its
                    // head and unlinking it. The owner can reuse the lookup
                    // needed for Service, including on a yielded turn.
                    int id = !ready.IsEmpty ? (int)ready[0] : canSteal ? PopShared() : first;
                    if (id == 0 && canSteal)
                    {
                        for (int j = 1; j < config.Workers; j++)
                        {
                            id = server.shards[(index + j) % config.Workers].PopShared(true);
                            if (id != 0) { Steals++; break; }
                        }
                    }
                    if (id == 0) continue;
                    ref var entry = ref server.live.Entry(id);
                    ref var c = ref entry.Transport;
                    if (!ready.IsEmpty)
                    {
                        ready = ready[1..];
                        c.Dispatch = Dispatch.Idle;
                        count--;
                    }
                    else if (!canSteal) UnlinkFirst(ref c);
#if RILL_IDLE_PROBES
                    remaining = config.IdleProbes;
#endif
                    Turns++;
                    turns++;
                    Outcome status;
                    var home = canSteal ? server.shards[c.Home] : this;
                    try
                    {
                        status = Service(ref c, ref entry.ProtocolState, id, home);
                        if (status == Outcome.Write) home.Completion?.PrepareWrite(id, ref c);
                    }
                    catch (Exception ex)
                    {
                        server.RecordFault(FaultSource.Turn, ex, c.Tag(id));
                        status = Outcome.Closed;
                    }
                    if (status == Outcome.Closed)
                    {
                        if (home.Completion == null || home.FinishClose(id, ref c)) server.Drop(id);
                        continue;
                    }
                    if (c.Start == c.End)
                    {
                        if (spare == null && c.Input is { Length: <= Connection.InitialInputBytes }) { spare = c.Input; c.Input = null; }
                        c.Release();
                    }
                    // Publication must be last: the slot may be serviced and reused immediately.
                    if (Protocols || Completion != null) { home.Publish(id, ref c, status); continue; }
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
