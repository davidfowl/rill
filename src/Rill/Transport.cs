using System.Diagnostics;

namespace Rill;

public sealed partial class Server
{
    sealed partial class Shard
    {
        Outcome Service(ref Connection c, int id, Shard home)
        {
            IProtocol? protocol = protocols ? (IProtocol)c.Handler : null;
            if (protocol != null)
            {
                c.Yielding = false;
                if (!c.Opened)
                {
                    c.Opened = true;
                    var context = new ConnectionContext(ref c, id, home.Timers, config.MaxResponseBytes);
                    protocol.OnOpen(ref context);
                    if (c.Pending.IsEmpty && !c.Closing && !c.Yielding)
                        return c.Paused ? Outcome.Paused : Outcome.Read;
                }
                // The ready bit keeps a timer refresh on the normal read path from
                // needing a second heap lock. Limit callbacks before trying I/O.
                for (int i = 0; i < 8 && c.TimerReady && !c.Closing && !c.Yielding; i++)
                {
                    if (c.TimerHead == 0 || !home.Timers.TryClaim(ref c.TimerHead, out int timerId))
                    {
                        c.TimerReady = false;
                        break;
                    }
                    var context = new ConnectionContext(ref c, id, home.Timers, config.MaxResponseBytes);
                    protocol.OnTimer(ref context, timerId);
                }
            }
            bool drain = config.Policy == Scheduling.Drain;
            bool rearm = config.Policy == Scheduling.Rearm;
            bool balanced = config.Policy == Scheduling.Balanced;
            // Edge-triggered sockets have to reach EAGAIN or stay on the run queue.
            bool yieldOnReply = rearm || (balanced && !Poll.Edge);
            int depth = Volatile.Read(ref count);
            int budget = adaptive ? depth switch
            {
                0 => config.Quantum * 4,
                < 8 => config.Quantum,
                < 32 => config.Quantum / 2,
                _ => config.Quantum / 4
            } : config.Quantum;
            if (balanced && depth < 8) budget = config.Quantum * 4;
            int frames = 64;
            while (!server.stopping)
            {
                if (c.Yielding) return Outcome.Runnable;
                if (!drain && (budget <= 0 || frames <= 0)) return Outcome.Runnable;
                // A continuously readable stream must still yield to expiring deadlines.
                if (drain && frames < 64 && Timers.Next != long.MaxValue && Timers.Next <= Stopwatch.GetTimestamp())
                    return Outcome.Runnable;
                if (!c.Pending.IsEmpty)
                {
                    int size = Math.Min(c.Pending.Length, drain ? 262144 : budget);
                    int n = Native.Write(c.Fd, c.Pending.Span[..size]);
                    if (n < 0 && Native.Again(Native.Error)) { Blocks++; return Outcome.Write; }
                    if (n <= 0) return Outcome.Closed;
                    WrittenBytes += n;
                    c.Pending = n == c.Pending.Length ? default : c.Pending[n..];
                    if (!drain) budget -= n;
                    if (rearm && !c.Pending.IsEmpty) return Outcome.Write;
                    if (protocol != null && c.Pending.IsEmpty && !c.Closing)
                    {
                        var context = new ConnectionContext(ref c, id, home.Timers, config.MaxResponseBytes);
                        protocol.OnWritable(ref context);
                        if (!c.Pending.IsEmpty && --frames <= 0) return Outcome.Runnable;
                        if (c.Yielding) return Outcome.Runnable;
                    }
                    if (yieldOnReply && c.Pending.IsEmpty && !c.Closing && c.Start == c.End)
                        return c.Paused ? Outcome.Paused : Outcome.Read;
                    continue;
                }
                if (c.Closing) return Outcome.Closed;
                if (c.Paused) return Outcome.Paused;
                if (c.Start != c.End)
                {
                    int available = c.End - c.Start;
                    var input = c.Input.AsSpan(c.Start, available);
                    if (protocol != null)
                    {
                        int start = c.Start;
                        var readContext = new ConnectionContext(ref c, id, home.Timers, config.MaxResponseBytes, true);
                        protocol.OnRead(ref readContext, input);
                        if (c.Start != start || c.Closing || c.Paused || c.Yielding)
                        {
                            frames--;
                            continue;
                        }
                        if (!c.Pending.IsEmpty) throw new InvalidOperationException("OnRead must consume input before replying.");
                    }
                    else
                    {
                        var reply = ((ISession)c.Handler).Receive(input);
                        if ((uint)reply.Consumed > (uint)available || reply.Output.Length > config.MaxResponseBytes ||
                            (reply.Consumed == 0 && !reply.Output.IsEmpty))
                            throw new InvalidOperationException("Invalid handler output");
                        if (reply.Consumed > 0 || reply.Close)
                        {
                            c.Start += reply.Consumed;
                            c.Pending = reply.Output;
                            c.Closing = reply.Close;
                            frames--;
                            continue;
                        }
                    }
                }
                Span<byte> tail = c.Tail(config.MaxInputBytes, ref spare);
                if (tail.IsEmpty) return Outcome.Closed;
                if (!drain && tail.Length > budget) tail = tail[..budget];
                int read = Native.Read(c.Fd, tail);
                if (read < 0 && Native.Again(Native.Error)) { Blocks++; return Outcome.Read; }
                if (read <= 0) return Outcome.Closed;
                c.End += read;
                ReadBytes += read;
                if (!drain) budget -= read;
            }
            return Outcome.Closed;
        }
    }
}
