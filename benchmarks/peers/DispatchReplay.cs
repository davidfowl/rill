// Compiled only into private copies by compare-dispatch-replay.sh.
// Use the actual worker loop. Replace the source of readiness and the
// protocol turn so TCP, application parsing and client pacing cannot vary.
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime;

namespace Rill;

readonly struct ReplayProtocol : IProtocol<long>
{
    public static void OnRead(ref ConnectionContext context, ref long state, ReadOnlySpan<byte> input)
        => throw new InvalidOperationException();

    static void Main()
    {
        if (!GCSettings.IsServerGC || Stopwatch.Frequency != 1_000_000_000)
            throw new PlatformNotSupportedException();
        Server<ReplayProtocol, long>.Replay();
    }
}

public sealed partial class Server<TProtocol, TState>
    where TProtocol : struct, IProtocol<TState> where TState : struct
{
    const int Sessions = 4096, Operations = 1 << 20;
    sealed class Source(Server<TProtocol, TState> owner, int size) : Poller
    {
        internal readonly long[] Tags = new long[Sessions];
        internal int Remaining;
        internal override bool Persistent => true;
        internal override void Arm(nint fd, bool write, bool first, long key) => throw new InvalidOperationException();
        internal override void Wake() { }
        public override void Dispose() { }
        internal override int Wait(Span<long> output, int timeoutUs, Span<byte> scratch)
        {
            if (Remaining == 0) { owner.stopping = true; return 0; }
            int start = (Operations - Remaining) & (Sessions - 1);
            if (size == 0)
            {
                // Stale generations and duplicates. Only slots 1 to 4 are live notifications.
                long a = Tags[0], b = Tags[1];
                ReadOnlySpan<long> mixed = [a ^ (1L << 47), a, a, b, Tags[2], b ^ (1L << 48), Tags[3], Tags[3]];
                mixed.CopyTo(output);
                Remaining = 0;
                return mixed.Length;
            }
            Tags.AsSpan(start, size).CopyTo(output);
            Remaining -= size;
            return size;
        }
    }

    // No threads, listener or descriptors are created by these constructors.
    Server(int size)
    {
        config = new Options { Workers = 1, Policy = Scheduling.Balanced, FinishReadyBatch = true };
        live = new(Sessions);
        var source = new Source(this, size);
        listenerPoll = source;
        listenerThread = Thread.CurrentThread;
        for (int i = 0; i < Sessions; i++)
        {
            int id = live.Add(new Connection(-1, 0) { Registered = true, Armed = true, Opened = true }, default);
            source.Tags[i] = live.At(id).Tag(id);
        }
        if (size != 0) new Random(1776).Shuffle(source.Tags);
        shards.Add(new Shard(this, source, size));
    }

    sealed partial class Shard
    {
        readonly int size;
        int position, invalid;
        internal Shard(Server<TProtocol, TState> server, Source source, int size)
        {
            this.server = server;
            this.size = size;
            config = server.config;
            Poll = source;
            Thread = Thread.CurrentThread;
            Timers = new Timers(source, Thread, TimerIndex.HierarchicalWheel, ownerOnly: true);
            admissions = new();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        Outcome ReplayTurn(ref Connection c, int id)
        {
            int i = position++;
            if (c.Dispatch != Dispatch.Idle || c.Next != 0) invalid++;
            if (size == 0)
            {
                ReadOnlySpan<int> order = [1, 2, 3, 4, 1, 5];
                if (i >= order.Length || id != order[i] || count != (i == 0 ? 3 : 5 - i) ||
                    c.TimerReady != (id == 3)) invalid++;
                if (i == 0)
                {
                    Notify(((Source)Poll).Tags[2], true);
                    Admit(5);
                    return Outcome.Runnable;
                }
                c.TimerReady = false;
            }
            else if (c.Tag(id) != ((Source)Poll).Tags[i & (Sessions - 1)] ||
                count != size - 1 - (i & (size - 1))) invalid++;
            return Outcome.Read;
        }

        internal long Measure()
        {
            position = 0;
            server.stopping = false;
            ((Source)Poll).Remaining = Operations;
            long before = GC.GetAllocatedBytesForCurrentThread();
            long start = Stopwatch.GetTimestamp();
            Loop();
            long elapsed = Stopwatch.GetTimestamp() - start;
            long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
            if (server.Failure != null || position != (size == 0 ? 6 : Operations) ||
                invalid != 0 || first != 0 || last != 0 || count != 0 || server.faults != 0 ||
                (size == 0 && Repeats != 2))
                throw new InvalidOperationException($"Invalid replay {size} {position} {invalid}", server.Failure);
            if (size != 0 && Turns > Operations && bytes != 0)
                throw new InvalidOperationException($"Allocated {bytes} bytes");
            return elapsed;
        }
    }

    internal static void Replay()
    {
        new Server<TProtocol, TState>(0).shards[0].Measure();
        foreach (int size in new[] { 1, 2, 4, 8, 16, 64 })
        {
            var worker = new Server<TProtocol, TState>(size).shards[0];
            worker.Measure();
            var ns = new long[5];
            for (int i = 0; i < ns.Length; i++) ns[i] = worker.Measure();
            Console.WriteLine($"{size},{Operations},{string.Join(',', ns)}");
        }
    }
}
