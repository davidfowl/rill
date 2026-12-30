using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace Rill;

public sealed partial class Server<TProtocol, TState>
    where TProtocol : struct, IProtocol<TState>
    where TState : struct
{
    sealed partial class Shard
    {
        // Per-connection scheduling policy. A tiny frame can use little byte
        // budget but still require a callback. Bound both kinds of work.
        const int TimerCallbacksBeforeIo = 8;
        // Charge one unit for OnRead progress or a write chained from
        // OnWritable. A protocol can consume many messages per callback.
        const int FramesPerTurn = 64;
        const int DrainSendChunkBytes = 256 * 1024; // Per syscall, not per response.

        // Depth counts other runnable connections on this worker. Give a
        // sparse queue more bytes per turn and a deep queue shorter turns.
        const int LightQueueDepth = 8;
        const int BusyQueueDepth = 32;
        const int MaxQuantumMultiplier = 4;

        // Opening a socket and expiring a deadline are cold relative to
        // request processing. Keep their code out of the I/O loop.
        [MethodImpl(MethodImplOptions.NoInlining)]
        Outcome StartTurn(ref Connection c, ref TState state, int id, Shard home)
        {
            if (!c.Opened)
            {
                c.Opened = true;
                var context = new ConnectionContext(ref c, id, home.Timers, config.MaxResponseBytes);
                TProtocol.OnOpen(ref context, ref state);
                if (c.Pending.IsEmpty && !c.Closing && !c.Yielding)
                    return c.Paused ? Outcome.Paused : Outcome.Read;
            }
            if (c.Woken)
            {
                // Clear first. A wake requested by this callback needs another turn.
                c.Woken = false;
                if (!c.Closing)
                {
                    var context = new ConnectionContext(ref c, id, home.Timers, config.MaxResponseBytes);
                    TProtocol.OnWake(ref context, ref state);
                }
            }
            // The ready bit keeps a timer refresh on the normal read path from
            // needing a second timer lock. Limit callbacks before trying I/O.
            for (int i = 0; i < TimerCallbacksBeforeIo && c.TimerReady && !c.Closing && !c.Yielding; i++)
            {
                if (c.TimerHead == 0 || !home.Timers.TryClaim(ref c.TimerHead, out int timerId))
                {
                    c.TimerReady = false;
                    break;
                }
                var context = new ConnectionContext(ref c, id, home.Timers, config.MaxResponseBytes);
                TProtocol.OnTimer(ref context, ref state, timerId);
            }
            return Outcome.Runnable;
        }

        // Output is flushed and the protocol asked to close. Closing now, with
        // input the server has not read, makes the OS send a reset that can
        // destroy the reply at the peer. Shut down sending so the peer sees the
        // end of the stream, then discard input until it closes or time runs out.
        const int LingerTimer = int.MinValue;
        Outcome Linger(ref Connection c, int id, Shard home)
        {
            if (c.Abortive || config.LingerMs == 0 || server.stopping) return Outcome.Closed;
            if (!c.Lingering)
            {
                c.Lingering = true;
                c.Paused = false;
                c.Start = c.End = 0; // buffered input is discarded with the rest
                if (c.TimerHead != 0) home.Timers.CancelAll(ref c.TimerHead);
                c.TimerReady = false;
                // The peer may already be gone. Then there is nothing to wait for.
                if (Native.shutdown(c.Fd, 1) != 0) return Outcome.Closed;
                home.Timers.Schedule(ref c.TimerHead, c.Tag(id),
                    Stopwatch.GetTimestamp() + config.LingerMs * Stopwatch.Frequency / 1000, LingerTimer);
            }
            else if (c.TimerReady) return Outcome.Closed; // the peer kept the connection open too long
            var scratch = c.Tail(config.MaxInputBytes, ref spare);
            for (int budget = config.Quantum; budget > 0;)
            {
                int read = home.Completion == null ? Native.Read(c.Fd, scratch) : home.Completion.Read(id, c.Fd, scratch);
                if (read == CompletionPoller.Waiting) return Outcome.Read;
                if (read == -1 && Native.Again(Native.Error)) return Outcome.Read;
                if (read <= 0) return Outcome.Closed; // end of stream or an error: the peer is done
                budget -= read;
            }
            return Outcome.Runnable;
        }

        Outcome Service(ref Connection c, ref TState state, int id, Shard home)
        {
            if (Protocols)
            {
                c.Yielding = false;
                if (c.NeedsStart)
                {
                    var startResult = StartTurn(ref c, ref state, id, home);
                    if (startResult != Outcome.Runnable) return startResult;
                }
            }
            bool drain = config.Policy == Scheduling.Drain;
            bool rearm = config.Policy == Scheduling.Rearm;
            bool balanced = config.Policy == Scheduling.Balanced;
            // Edge-triggered sockets have to reach EAGAIN or stay on the run queue.
            bool yieldOnReply = rearm || (balanced && !Poll.Edge);
#if RILL_POLL_PAIR
            bool exhausted = false;
#endif
            int depth = Volatile.Read(ref count);
            int budget = adaptive ? depth switch
            {
                0 => config.Quantum * MaxQuantumMultiplier,
                < LightQueueDepth => config.Quantum,
                < BusyQueueDepth => config.Quantum / 2,
                _ => config.Quantum / 4
            } : config.Quantum;
            if (balanced && depth < LightQueueDepth) budget = config.Quantum * MaxQuantumMultiplier;
            int frames = FramesPerTurn;
            while (!server.stopping)
            {
                if (c.Yielding) return Outcome.Runnable;
                if (!drain && (budget <= 0 || frames <= 0)) return Outcome.Runnable;
                // A continuously readable stream must still yield to expiring deadlines.
                if (drain && frames < FramesPerTurn && Timers.Next != long.MaxValue && Timers.Next <= Stopwatch.GetTimestamp())
                    return Outcome.Runnable;
                if (!c.Pending.IsEmpty)
                {
                    int size = Math.Min(c.Pending.Length, drain ? DrainSendChunkBytes : budget);
                    int n = home.Completion == null ? c.Pending.Send(c.Fd, size) : home.Completion.Write(id, ref c, size);
                    if (n == CompletionPoller.Waiting) return Outcome.Write;
                    if (n == -1 && Native.Again(Native.Error)) { Blocks++; return Outcome.Write; }
                    if (n <= 0) return Outcome.Closed;
                    WrittenBytes += n;
                    c.Pending.Advance(n);
                    if (!drain) budget -= n;
                    if (rearm && !c.Pending.IsEmpty) return Outcome.Write;
                    if (Protocols && c.Pending.IsEmpty && !c.Closing)
                    {
                        var context = new ConnectionContext(ref c, id, home.Timers, config.MaxResponseBytes);
                        TProtocol.OnWritable(ref context, ref state);
                        if (!c.Pending.IsEmpty && --frames <= 0) return Outcome.Runnable;
                        if (c.Yielding) return Outcome.Runnable;
                    }
                    if (yieldOnReply && c.Pending.IsEmpty && !c.Closing && c.Start == c.End)
                        return c.Paused ? Outcome.Paused : Outcome.Read;
                    continue;
                }
                if (c.Closing) return Linger(ref c, id, home);
                if (c.Paused) return Outcome.Paused;
                if (c.Start != c.End)
                {
                    int available = c.End - c.Start;
                    var input = c.Input.AsSpan(c.Start, available);
                    int start = c.Start;
                    var readContext = new ConnectionContext(ref c, id, home.Timers, config.MaxResponseBytes, true);
                    TProtocol.OnRead(ref readContext, ref state, input);
                    if (c.Start != start || c.Closing || c.Paused || c.Yielding)
                    {
                        frames--;
                        continue;
                    }
                    if (!c.Pending.IsEmpty) throw new InvalidOperationException("OnRead must consume input before replying.");
                }
#if RILL_POLL_PAIR
                // Only this turn's short read can suppress the final probe.
                // Buffered frames, output and budget yields take precedence.
                if (exhausted) return Outcome.Read;
#endif
                Span<byte> tail = c.Tail(config.MaxInputBytes, ref spare);
                if (tail.IsEmpty) return Outcome.Closed;
                if (!drain && tail.Length > budget) tail = tail[..budget];
                int read = home.Completion == null ? Native.Read(c.Fd, tail) : home.Completion.Read(id, c.Fd, tail);
                if (read == CompletionPoller.Waiting) return Outcome.Read;
                if (read == -1 && Native.Again(Native.Error)) { Blocks++; return Outcome.Read; }
                if (read <= 0) return Outcome.Closed;
#if RILL_POLL_PAIR
                exhausted = server.shortReads && !c.RequireDrain && read < tail.Length;
#endif
                c.End += read;
                ReadBytes += read;
                if (!drain) budget -= read;
            }
            return Outcome.Closed;
        }
    }
}
