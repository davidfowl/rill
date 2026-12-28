using System.Diagnostics;
using System.Security.Cryptography;
using Lab;
using Rill;
using static System.Diagnostics.Stopwatch;
using Phase = SenderTrace.Phase;

// One outstanding update per socket. A sender owns a disjoint slice of
// connections. Every timed send has a matching checked receive, including
// the outstanding tail when the measurement window closes.
static class RefreshLab
{
    const string Header = "engine,run,clients,seconds,updates,expired,updates_s,cpu_s,cpu_us_update,p50_us,p99_us,p999_us,max_us,miss_50ms,least,most,rss_before_MiB,rss_after_MiB,allocated_B,gen0";
    const string Extra = ",workers,senders,window,refill,masks,client_cores,server_cores,client_us_update,turns,polls,blocked,throttled_ms,rate,scheduled_p99_us,dispatch_p99_us,idle_ms,ordering,server_voluntary,server_involuntary,client_voluntary,client_involuntary,client_user_s,server_user_s,arms,steals,completions,client_polls,events,repeat_events,read_probes,empty_reads,fallbacks,pacing,dispatch_by_end,verified_by_end,dispatch_miss_500us,scheduled_miss_500us,early_reads,early_empty,vm_steal_pct,late_dispatch_s,late_after_dispatch_s";
    internal static void Pressure(string[] args)
    {
        if (args is [_, "header"]) { Console.WriteLine(Header + Extra); return; }
        if (args.Length is not (11 or 12) && !(args.Length == 13 && args[12] is "eager" or "pooled" or "batch" or "sleep" or "pooled-batch" or "pooled-sleep" or "pooled-due" or "pooled-elastic" or "pooled-catchup" or "split"))
            throw new ArgumentException("pressure <engine> <clients> <seconds> <warm> <run> <workers> <senders> <window> <refill> <single|buffer> [updates/s [eager|pooled|batch|sleep|pooled-batch|pooled-sleep|pooled-due|pooled-elastic|pooled-catchup|split]]");
        int N(int i) => int.Parse(args[i]);
        Run(args[1], N(2), N(3), N(4), N(5), N(6), N(7), N(8), N(9), args[10], args.Length >= 12 ? N(11) : 0, true,
            args[0] == "pressure-shards", args.Length == 13 ? args[12] : "fixed");
    }

    // Sample outside the timed interval. Counts include all threads alive
    // at both endpoints. Short-lived management threads may be missed.
    readonly record struct Switches(long Voluntary, long Involuntary)
    {
        internal static Dictionary<string, Switches>? Capture(params int[] pids)
        {
            if (!OperatingSystem.IsLinux()) return null;
            var result = new Dictionary<string, Switches>();
            foreach (int pid in pids)
            foreach (var path in Directory.EnumerateDirectories($"/proc/{pid}/task"))
            {
                try
                {
                    long voluntary = 0, involuntary = 0;
                    foreach (string line in File.ReadLines(path + "/status"))
                    {
                        if (line.StartsWith("voluntary_ctxt_switches:", StringComparison.Ordinal))
                            voluntary = long.Parse(line.AsSpan(line.IndexOf(':') + 1));
                        if (line.StartsWith("nonvoluntary_ctxt_switches:", StringComparison.Ordinal))
                            involuntary = long.Parse(line.AsSpan(line.IndexOf(':') + 1));
                    }
                    result.Add(path, new(voluntary, involuntary));
                }
                catch (IOException) { } // Thread just exited.
            }
            return result;
        }

        internal static Switches? Delta(int[] pids, Dictionary<string, Switches>? start)
        {
            if (start == null) return null;
            long voluntary = 0, involuntary = 0;
            foreach (var (thread, end) in Capture(pids)!)
                if (start.TryGetValue(thread, out var old))
                {
                    voluntary += end.Voluntary - old.Voluntary;
                    involuntary += end.Involuntary - old.Involuntary;
                }
            return new(voluntary, involuntary);
        }
    }

    internal static long? Throttled()
    {
        const string path = "/sys/fs/cgroup/cpu.stat";
        if (!OperatingSystem.IsLinux() || !File.Exists(path)) return null;
        foreach (var line in File.ReadLines(path))
            if (line.StartsWith("throttled_usec ", StringComparison.Ordinal) && long.TryParse(line.AsSpan(15), out long n)) return n;
        return null;
    }

    // The guest-wide steal counter includes all vCPUs, regardless of taskset.
    // Only report the fraction of guest ticks. No correction to measured rates.
    internal static (long Total, long Stolen)? GuestCpu()
    {
        if (!OperatingSystem.IsLinux()) return null;
        string? line;
        try { line = File.ReadLines("/proc/stat").FirstOrDefault(); }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
        if (line == null) return null;
        string[] fields = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (fields.Length < 9 || fields[0] != "cpu") return null;
        long total = 0;
        // The last two guest fields are already counted in user and nice.
        long stolen = 0;
        for (int i = 1; i <= 8; i++)
        {
            if (!long.TryParse(fields[i], out long ticks)) return null;
            total += ticks;
            if (i == 8) stolen = ticks;
        }
        return (total, stolen);
    }

    // The paired diagnostic assigns a sender only sockets with the same
    // admission ordinal modulo the number of workers. Within that group,
    // order is still random. Regular comparisons use the global shuffle.
    internal static int[] Order(int count, int groups)
    {
        if (groups < 1 || count < 1 || count % groups != 0) throw new ArgumentOutOfRangeException();
        var order = new int[count];
        var random = new Random(1776);
        int size = count / groups;
        for (int group = 0; group < groups; group++)
        {
            int start = group * size;
            for (int i = 0; i < size; i++) order[start+i] = group + groups * i;
            for (int i = start + size - 1; i > start; i--)
            {
                int j = start + random.Next(i - start + 1);
                (order[i], order[j]) = (order[j], order[i]);
            }
        }
        return order;
    }

    // A single listener needs serial admission so the ordinal identifies its
    // worker. Independent listeners can upgrade concurrently to avoid expiring
    // earlier connections during a long cold start. Join before warm-up.
    static void OpenReplicas(RuntimeHosts server, int[] cpus, List<Peer> peers, int clients)
    {
        var opened = new Peer[clients];
        var threads = new List<Thread>(cpus.Length);
        Exception? failure = null;
        long start = GetTimestamp();
        try
        {
            for (int lane = 0; lane < cpus.Length; lane++)
            {
                int index = lane;
                var thread = new Thread(() =>
                {
                    try
                    {
                        ThreadPlacement.Pin(cpus[index]);
                        for (int i = index; i < clients; i += cpus.Length)
                        {
                            var p = opened[i] = new Peer(server.PortFor(i));
                            p.Upgrade();
                            p.Update(i);
                            p.Verify();
                        }
                    }
                    catch (Exception ex) { Interlocked.CompareExchange(ref failure, ex, null); }
                }) { IsBackground = true };
                thread.Start();
                threads.Add(thread);
            }
        }
        finally
        {
            foreach (var thread in threads) thread.Join();
            // Transfer partially opened connections to Run's cleanup path too.
            foreach (var peer in opened) if (peer != null) peers.Add(peer);
        }
        if (failure != null) throw new IOException("Replica admission failed", failure);
        Console.Error.WriteLine($"ADMISSION_US,{(long)GetElapsedTime(start).TotalMicroseconds}");
    }

    internal static void Run(string engine, int clients, int seconds, int warm, int run,
        int workers = 2, int senders = 2, int window = 64, int refill = 64, string masks = "single",
        int rate = 0, bool details = false, bool shards = false, string pacing = "fixed")
    {
        bool elastic = pacing == "pooled-elastic";
        bool claimDue = pacing == "pooled-due";
        bool catchUp = pacing == "pooled-catchup";
        bool sleep = claimDue || catchUp || pacing is "sleep" or "pooled-sleep";
        bool eager = pacing == "eager", pooled = elastic || claimDue || catchUp || pacing is "pooled" or "pooled-batch" or "pooled-sleep";
        bool batch = elastic || sleep || pacing is "batch" or "pooled-batch";
        bool lanes = details && Environment.GetEnvironmentVariable("RILL_WS_LANES") == "1";
        bool runtime = details && Environment.GetEnvironmentVariable("RILL_WS_RUNTIME") == "1";
        int workNs = details ? int.Parse(Environment.GetEnvironmentVariable("RILL_WS_CLIENT_WORK_NS") ?? "0") : 0;
        if (workNs != 0 && (workNs is < 0 or > 10000 || !lanes || !pooled || !sleep))
            throw new ArgumentException("Client work requires 1-10000 ns, lane counters and sleeping pooled pacing");
        if (lanes && (!OperatingSystem.IsLinux() || !Environment.Is64BitProcess || rate <= 0 || pacing == "split"))
            throw new ArgumentException("Lane counters require paced inline verification on 64-bit Linux");
        int timerSlack = lanes ? int.Parse(Environment.GetEnvironmentVariable("RILL_WS_TIMER_SLACK_NS") ?? "0") : 0;
        if (timerSlack != 0 && (timerSlack is < 1 or > 1_000_000 || !sleep))
            throw new ArgumentException("Timer slack requires sleeping senders and 1-1000000 ns");
        int idleMs = details && Environment.GetEnvironmentVariable("RILL_WS_IDLE_MS") is { } idle ? int.Parse(idle) : 3000;
        string ordering = details ? Environment.GetEnvironmentVariable("RILL_WS_ORDER") ?? "linear" : "linear";
        if (idleMs is not (0 or 3000) || ordering is not ("linear" or "shuffle" or "paired")) throw new ArgumentException();
        string completions = details ? Environment.GetEnvironmentVariable("RILL_WS_COMPLETIONS") ?? "fifo" : "fifo";
        if (completions is not ("fifo" or "ready" or "ready-all" or "tail")) throw new ArgumentException(nameof(completions));
        bool tailFirst = completions == "tail";
        bool drainEvents = completions == "ready-all";
        bool readyFirst = drainEvents || completions == "ready";
        bool readyBatch = readyFirst && pacing is "pooled-sleep" or "pooled-batch";
        if (drainEvents && !readyBatch)
            throw new ArgumentException("Draining returned events requires grouped pooled pacing");
        if (readyFirst && !OperatingSystem.IsLinux()) throw new PlatformNotSupportedException();
        int probes = details ? int.Parse(Environment.GetEnvironmentVariable("RILL_WS_READ_PROBES") ?? "0") : 0;
        if (probes is < 0 or > 256 || (probes > 0 && (readyFirst || !OperatingSystem.IsLinux())))
            throw new ArgumentException("Read probes require Linux FIFO mode and a limit from 0 through 256");
        if (eager && (!OperatingSystem.IsLinux() || readyFirst || rate <= 0 || probes != 0))
            throw new ArgumentException("Eager pacing requires a positive rate, Linux FIFO mode and no read retries");
        if ((batch || pooled) && (readyFirst && !readyBatch || rate <= 0 || probes != 0))
            throw new ArgumentException("Grouped or pooled pacing requires a positive rate, no read retries and a compatible completion order");
        if (elastic && (!OperatingSystem.IsLinux() || refill > window / 2))
            throw new ArgumentException("Elastic pacing requires Linux and room for at least two refills");
        if (catchUp && (refill >= window || completions != "fifo"))
            throw new ArgumentException("Catch-up requires a FIFO window larger than the normal refill");
        if (sleep && (!OperatingSystem.IsLinux() || !Environment.Is64BitProcess || Frequency != 1_000_000_000))
            throw new PlatformNotSupportedException("Sleep pacing requires 64-bit Linux with a nanosecond clock");
#if RILL_SENDER_TRACE
        if (readyFirst || eager || probes != 0 || rate <= 0)
            throw new ArgumentException("Trace a paced FIFO run without read retries");
#endif
        long emptyReads = 0, fallbacks = 0;
        long nextArrival = -1;
        long dispatched = 0, verified = 0, earlyReads = 0, earlyEmpty = 0;
        long lateDispatch = 0, lateAfter = 0, lateCount = 0;
        long halfMillisecond = (Frequency + 1999) / 2000;
        bool timedIdle = idleMs != 0;
        if (clients is < 1024 or > 1048576 || clients % 1024 != 0 || seconds < 4 || warm < 1 ||
            senders is < 1 or > 128 || workers is < 1 or > 128 ||
            window < 1 || window > clients / senders || refill < 1 || refill > window ||
            masks is not ("single" or "buffer") || rate < 0 || (rate != 0 && rate < clients))
            throw new ArgumentOutOfRangeException();
        if (ordering == "paired" && (workers != senders || clients % senders != 0))
            throw new ArgumentException("Paired order requires one sender per worker and equal partitions");
        bool prime = details && rate > 0 && Environment.GetEnvironmentVariable("RILL_WS_PACED_WARMUP") == "1";
        int primer = prime ? rate / 8 : 0;
        long primed = 0;
#if RILL_PACE_TIMELINE
        if (rate == 0 || Frequency != 1_000_000_000)
            throw new ArgumentException("The arrival timeline needs a paced run and a nanosecond clock");
#endif
        string driver = details ? Environment.GetEnvironmentVariable("RILL_WS_DRIVER") ?? "direct" : "direct";
#if RILL_DELAY_REPLY
        bool delay = Environment.GetEnvironmentVariable("RILL_WS_DELAY") == "1";
        if (delay && (!details || engine != "match-aot-speed-wheel" || pacing is not ("pooled-batch" or "pooled-sleep") ||
            masks != "buffer" || driver != "direct" || shards))
            throw new ArgumentException("Delayed replies need one matched Rill AOT server and direct pooled buffered groups");
#else
        if (Environment.GetEnvironmentVariable("RILL_WS_DELAY") == "1")
            throw new ArgumentException("Build the client and server with RILL_DELAY_REPLY");
#endif
#if RILL_HANDOFFS
        if (!lanes || driver != "direct" || completions != "fifo" || window != 16 || refill != window ||
            pacing != "pooled-sleep" || ordering != "paired" || senders != 4 || workers != 4 ||
            clients != 4096 || idleMs != 3000)
            throw new ArgumentException("Handoff tracing requires the paired Linux 16-slot FIFO experiment");
#endif
#if RILL_REFILL_TRACE
        if (driver != "direct" || completions != "fifo" || Frequency != 1_000_000_000 ||
            (!catchUp && (window != refill || pacing is not ("pooled-batch" or "pooled-sleep"))))
            throw new ArgumentException("Refill tracing requires full direct FIFO groups and nanosecond ticks");
#endif
#if RILL_RECOVERY
        bool gated = Environment.GetEnvironmentVariable("RILL_RECOVERY_PAUSE") == "1";
        if (!lanes || !pooled || !sleep || claimDue || driver != "direct" || completions != "fifo" ||
            (!catchUp && refill != window))
            throw new ArgumentException("Recovery tracing requires full direct FIFO groups with sleeping pooled arrivals");
#else
        if (Environment.GetEnvironmentVariable("RILL_RECOVERY_PAUSE") == "1")
            throw new ArgumentException("The pause control requires the RILL_RECOVERY diagnostic build");
#endif
        if (tailFirst && (driver != "direct" || refill != window || probes != 0 ||
            (rate > 0 && pacing is not ("pooled-sleep" or "pooled-batch" or "pooled-due"))))
            throw new ArgumentException("Tail-first verification requires full direct groups and no read retries");
#if RILL_REPLY_WAITS
        if (driver != "direct" || readyFirst || probes != 0 || eager || elastic || pacing == "split")
            throw new ArgumentException("Reply switch counters require direct blocking verification");
#endif
        if (driver != "direct" && (driver is not ("staged" or "send" or "duplex") ||
            !OperatingSystem.IsLinux() || !Environment.Is64BitProcess || shards || readyFirst || probes != 0 ||
            window > 32 || refill != window || masks != "buffer" ||
            (rate > 0 && pacing is not ("pooled-batch" or "pooled-sleep"))))
            throw new ArgumentException("Batch drivers require Linux FIFO, buffered masks, full refills up to 32 and pooled batch pacing");
        var senderCpus = details ? ThreadPlacement.Read("RILL_WS_SENDER_CPUS", senders) : null;
        int[]? verifier = null;
        if (pacing == "split")
        {
#if RILL_SENDER_TRACE || RILL_PACE_TIMELINE || RILL_TIMING
            throw new ArgumentException("Run split verification with the plain client");
#else
            verifier = ThreadPlacement.Read("RILL_WS_VERIFIER_CPUS", 1);
            if (!OperatingSystem.IsLinux() || !Environment.Is64BitProcess || Frequency != 1_000_000_000 ||
                senders != 1 || !prime || !timedIdle || shards || readyFirst || probes != 0 ||
                window > clients - clients / 1024 || masks != "buffer" || (long)rate * seconds > int.MaxValue ||
                senderCpus == null || verifier == null || senderCpus[0] == verifier[0])
                throw new ArgumentException("Split needs two distinct pinned Linux CPUs, one sender, FIFO, buffered masks, an active-session window, idle expiry and a paced primer");
#endif
        }
        bool managed = RuntimePeer.Controlled(engine);
        if (ThreadPlacement.Read("RILL_WS_WORKER_CPUS", workers) != null &&
            (shards || !(engine == "aot" || engine.StartsWith("match-", StringComparison.Ordinal))))
            throw new ArgumentException("Worker pinning requires one matched or sample AOT WebSocket server");
        if (!managed && !RuntimePeer.SharedOnly(engine) && engine is not ("cpp" or "tokio" or "aot" or "match-tokio" or "match-cpp" or "match-aot" or "match-aot-wheel" or "match-aot-speed-wheel" or "match-aot-small" or "match-aot-reuse" or "aot-small" or "aot-reference") &&
            (timedIdle || engine is not ("libuv" or "kestrel" or "netty")))
            throw new ArgumentException(nameof(engine));
        var replicas = shards ? ThreadPlacement.Read("RILL_WS_REPLICA_CPUS", workers) : null;
        if (shards && (replicas == null || senderCpus == null || ordering != "paired" ||
            Environment.GetEnvironmentVariable("RILL_SERVER_CPUS") != null))
            throw new ArgumentException("pressure-shards needs paired order, sender and replica CPU lists and no shared server mask");
        using var client = Process.GetCurrentProcess();
#if RILL_ARRIVALS
        if (!prime || !timedIdle || shards || readyFirst || probes != 0 || ordering == "linear" ||
            verifier != null || engine is not ("match-tokio" or "match-cpp" or "match-aot-speed-wheel"))
            throw new ArgumentException("Arrival stamps require a matched server, primer, idle expiry and ordered FIFO checks");
        using var records = new ArrivalRecords(clients);
        var arrivals = new ArrivalStages();
        int[]? originalId = null;
#if RILL_RX_CLOCK
        if (driver != "direct" || pacing != "pooled-sleep" || !lanes)
            throw new ArgumentException("Receive clocks need a direct, paced FIFO or tail-first client");
#endif
#endif
        using var server = new RuntimeHosts(engine, "ws", workers, idleMs, clients, replicas);
        RuntimePeer? gcProbe = engine is "aot" or "match-aot-speed-wheel" && !shards && Environment.GetEnvironmentVariable("RILL_WS_GC") == "1"
            ? server.Single : null;
        gcProbe?.GcCheckpoint(); // initialize the signal path
        gcProbe?.GcCheckpoint(); // blank interval
        gcProbe?.GcCheckpoint(); // before admission
        var peers = new List<Peer>(clients);
        var threads = new List<Thread>();
        using var ready = new CountdownEvent(senders);
        using var go = new ManualResetEventSlim();
        using var finished = new CountdownEvent(senders);
        using var sampled = new ManualResetEventSlim();
        var histogram = new Histogram();
        var scheduled = new Histogram();
        var dispatch = new Histogram();
        var counts = new int[clients];
        long startTime = 0, deadline = 0, clientPolls = 0;
        Exception? failure = null;
        try
        {
            if (replicas != null) OpenReplicas(server, replicas, peers, clients);
            else for (int i = 0; i < clients; i++)
            {
                var p = new Peer(server.PortFor(i));
                peers.Add(p);
#if RILL_RX_CLOCK
                ReceiveClock.Enable(p);
#endif
                p.Upgrade();
                p.Update(i);
#if RILL_RX_CLOCK
                if (i == 0) { ReceiveClock.CheckSetup(p); continue; }
#endif
                p.Verify();
            }
            gcProbe?.GcCheckpoint(); // all upgrades and initial updates verified
            if (ordering != "linear")
            {
                var original = peers.ToArray();
                var order = Order(clients, ordering == "paired" ? senders : 1);
#if RILL_ARRIVALS
                originalId = order;
#endif
                for (int i = 0; i < clients; i++) peers[i] = original[order[i]];
            }
            long until = GetTimestamp() + warm * Frequency;
            long primeAt = prime ? until - Frequency / 8 : until;
            for (int i = 0; i < senders; i++)
            {
                int lane = i;
                int start = i * clients / senders;
                int end = (i + 1) * clients / senders;
                var thread = new Thread(() =>
                {
                    bool signalled = false, completed = false;
                    try
                    {
                        var h = new Histogram();
                        var due = rate == 0 ? null : new Histogram();
                        var lag = rate == 0 ? null : new Histogram();
                        // Create the verifier before narrowing this thread's inherited CPU mask.
                        using var split = verifier == null ? null :
                            new SplitSender(peers, counts, window, verifier[0], h, due!, lag!);
                        if (senderCpus != null) ThreadPlacement.Pin(senderCpus[lane]);
                        if (timerSlack != 0)
                        {
                            int prior = ArrivalBatch.SetTimerSlack(timerSlack);
                            Console.Error.WriteLine($"SLACK,{lane},{prior},{timerSlack}");
                        }
                        using var io = driver == "direct" ? null : new RingBatch(window, driver);
                        // An out-of-order reply is identified by its socket. FIFO
                        // needs only one timestamp per slot in the rolling window.
                        using var poller = readyFirst ? Poller.Create(EpollMode.Level) : null;
                        if (poller != null)
                            for (int id = start; id < end; id++) poller.Arm(peers[id].Fd, false, true, id);
                        var events = readyFirst ? new long[Math.Min(window, 64)] : null;
                        var scratch = poller == null ? null : new byte[poller.ScratchBytes(events!.Length)];
                        long polls = 0, misses = 0, waits = 0;
                        long workCpu = 0;
                        long expandedGroups = 0, expandedUpdates = 0;
#if RILL_RECOVERY
                        RecoveryProbe recovery = default;
#endif
                        long late = 0, beforeSend = 0, afterSend = 0;
                        long starts = 0, completionsInWindow = 0, hits = 0, empty = 0;
                        var timestamps = new long[readyFirst ? end - start : window];
                        var partial = readyFirst ? new Peer.PendingReply[end - start] : null;
                        var targets = new long[timestamps.Length];
                        var buffer = masks == "buffer" ? new byte[8192] : null;
                        int maskPosition = 8192;
                        int offset = start;
                        var reply = elastic ? new byte[18] : null;
                        int received = 0;
                        SenderTrace trace = default;
#if RILL_HANDOFFS
                        var groups = lane == 0 ? new HandoffTrace(rate, seconds) : null;
#endif
#if RILL_REFILL_TRACE
                        RefillTrace refills = default;
#endif
#if RILL_REPLY_WAITS
                        ReplyWaits replyWaits = default;
#endif
#if RILL_ARRIVALS
                        var stages = new ArrivalStages();
#endif
#if RILL_PACE_TIMELINE
                        var sent = new PaceTimeline(seconds);
                        var checkedReplies = new PaceTimeline(seconds);
                        long firstLag = -1;
#endif
#if RILL_SENDER_WAITS
                        using var gaps = new SenderGaps();
                        trace.Gaps = gaps;
#endif

                        void Drive(bool timed, long origin, long stop, long limit)
                        {
                            if (timed && split != null)
                            {
                                offset = split.Drive(offset, origin, stop, checked((int)limit), rate, refill);
                                starts = split.Starts;
                                completionsInWindow = split.Verified;
                                late = split.Late;
                                beforeSend = split.BeforeSend;
                                afterSend = split.AfterSend;
                                return;
                            }
                            int read = 0, write = 0, pending = 0;
                            int head = 0, length = 0;
                            long ordinal = lane;
                            bool paced = timed && rate > 0;
                            trace.Start(timed ? origin : GetTimestamp());
#if RILL_PACE_TIMELINE
                            firstLag = -1;
                            sent.Start(origin);
                            checkedReplies.Start(origin);
#endif
                            while (true)
                            {
                                if (paced ? ordinal >= limit : GetTimestamp() >= stop) break;
#if RILL_HANDOFFS
                                long targetFirst = 0, dispatchFirst = 0;
#endif
                                // Elastic FIFO keeps one group pending after verification.
                                // If its oldest reply is missing, it can borrow extra slots.
                                int fillTo = catchUp ? refill : elastic ? Math.Max(pending, refill) + refill : window;
                                if (paced && batch)
                                {
                                    // Refill only the free tail of the window. Older replies
                                    // stay in flight. Silent slots take space but no ordinal.
                                    int free = fillTo - pending;
                                    int size = readyBatch ? ArrivalBatch.ReadySlots(timestamps, start, offset, free, timedIdle)
                                        : timedIdle ? ArrivalBatch.ActiveSlots(start, end, offset, free) : free;
                                    if (readyBatch) fillTo = pending + size;
                                    if (size > 0)
                                    {
                                        trace.Enter(Phase.Pace, GetTimestamp());
                                        if (claimDue)
                                        {
                                            ordinal = ArrivalBatch.ClaimDue(ref nextArrival, size, limit, origin, rate, ref waits);
                                        }
                                        else
                                        {
                                            if (catchUp)
                                            {
                                                int active = timedIdle ? ArrivalBatch.ActiveSlots(start, end, offset, window) : window;
                                                ordinal = ArrivalBatch.TryClaimBacklog(ref nextArrival, limit, GetTimestamp() - origin,
                                                    rate, senders, window, active);
                                                if (ordinal < 0) ordinal = ArrivalBatch.Claim(ref nextArrival, size);
                                                else
                                                {
                                                    fillTo = window;
                                                    size = active;
                                                    expandedGroups++;
                                                    expandedUpdates += size;
                                                }
                                            }
                                            else if (pooled) ordinal = ArrivalBatch.Claim(ref nextArrival, size);
                                            if (ordinal < limit)
                                            {
                                                long last = ArrivalBatch.Last(ordinal, limit, pooled ? 1 : senders, size);
                                                long release = (long)(((Int128)last * Frequency) / rate);
#if RILL_RECOVERY
                                                if (gated && origin == startTime) release = RecoveryProbe.Release(release);
#endif
                                                ArrivalBatch.Wait(origin + release, sleep);
                                            }
                                        }
                                        trace.Enter(Phase.Other, GetTimestamp());
                                        if (ordinal >= limit) break;
                                        // Charge only new arrivals after release, before dispatch.
                                        // Older pending replies already paid on the previous fill.
                                        // Work may overlap service of those outstanding requests.
                                        if (workNs != 0)
                                            workCpu += SenderCpu.Spend(Math.Min(size, limit - ordinal) * workNs);
                                    }
                                }
                                while (pending < fillTo && (!paced || ordinal < limit))
                                {
                                    // In pooled mode the next available sender claims the next
                                    // global arrival before encoding. Keep its own socket order.
                                    // Skip silent sockets without claiming an arrival or moving
                                    // the FIFO cursor beyond the last outstanding request.
                                    if (paced && pooled && !batch && (!timedIdle || offset % 1024 != 0))
                                    {
                                        ordinal = Interlocked.Increment(ref nextArrival);
                                        if (ordinal >= limit) break;
                                    }
                                    // A fixed window defers verification while waiting for
                                    // future arrivals. Use spare time to check the FIFO head
                                    // without waiting for a reply or advancing the send clock.
                                    long target = paced ? origin + (long)(((Int128)ordinal * Frequency) / rate) : 0;
                                    if (paced && eager)
                                        while (pending > 0 && GetTimestamp() < target && Drain(1, true)) { }
                                    int id = offset;
                                    int slot = readyFirst ? id - start : write;
                                    // Preserve send order even if one socket falls a
                                    // full rotation behind. Never pipeline a socket.
                                    if (readyFirst && timestamps[slot] != 0) break;
                                    if (++offset == end) offset = start;
                                    // FIFO retains the original batch boundaries.
                                    // Ready mode counts actual outstanding sends.
                                    if (readyFirst && timed && timedIdle && id % 1024 == 0) continue;
                                    if (!timed || !timedIdle || id % 1024 != 0)
                                    {
                                        if (paced)
                                        {
                                            targets[slot] = target;
                                            if (!batch)
                                            {
                                                trace.Enter(Phase.Pace, GetTimestamp());
                                                while (GetTimestamp() < target) Thread.SpinWait(1);
                                            }
                                            if (!pooled) ordinal += senders;
                                            else if (batch) ordinal++;
                                        }
                                        timestamps[slot] = GetTimestamp();
#if RILL_HANDOFFS
                                        if (dispatchFirst == 0)
                                        {
                                            targetFirst = targets[slot];
                                            dispatchFirst = timestamps[slot];
                                        }
#endif
                                        trace.Dispatch(timestamps[slot], targets[slot]);
                                        if (paced)
                                        {
                                            if (timestamps[slot] < target) throw new IOException("Early dispatch");
#if RILL_PACE_TIMELINE
                                            if (firstLag < 0) firstLag = timestamps[slot] - target;
                                            sent.Observe(timestamps[slot], starts);
#endif
                                            if (timestamps[slot] < stop) starts++;
                                            lag!.Add(timestamps[slot] - targets[slot]);
                                        }
                                        if (buffer == null) peers[id].Update(id % 17 - 8);
                                        else
                                        {
                                            if (maskPosition == buffer.Length)
                                            {
                                                RandomNumberGenerator.Fill(buffer);
                                                maskPosition = 0;
                                            }
                                            int delta = id % 17 - 8;
#if RILL_DELAY_REPLY
                                            // Pooled groups increment ordinal before encoding.
                                            // Exclude setup, free-running warm-up and the paced primer.
                                            if (delay && paced && origin == startTime && ordinal % MatchedProtocol.DelayEvery == 0)
                                                delta = MatchedProtocol.DelayMarker;
#endif
                                            if (io != null) io.Stage(peers[id], delta, buffer.AsSpan(maskPosition, 4));
                                            else peers[id].Update(delta, buffer.AsSpan(maskPosition, 4));
                                            maskPosition += 4;
                                        }
                                        trace.Enter(Phase.Other, GetTimestamp());
                                    }
                                    if (++write == window) write = 0;
                                    pending++;
                                }
                                io?.Flush();
#if RILL_HANDOFFS
                                long sent = GetTimestamp();
#endif
                                if (elastic)
                                {
                                    // Never reissue on a socket before checking its reply.
                                    // Stop on EAGAIN. At the cap block only for enough room
                                    // to send one group, even if the FIFO wraps.
                                    if (pending > refill && !Drain(pending - refill, true) && pending > window - refill)
                                    {
                                        if (timed) waits++;
                                        Drain(pending - (window - refill));
                                    }
                                }
                                else Drain(catchUp ? pending : Math.Min(refill, pending));
#if RILL_HANDOFFS
                                if (paced && origin == startTime)
                                    groups?.Add(targetFirst, dispatchFirst, sent, GetTimestamp());
#endif
#if RILL_REFILL_TRACE
                                if (paced) refills.EndGroup();
#endif
                            }
                            Drain(pending);

                            bool Drain(int n, bool probe = false)
                            {
#if RILL_REPLY_WAITS
                                bool first = true;
#endif
                                // A fixed refill can leave a readable reply sitting
                                // behind the next pacing wait. Optionally consume the rest
                                // of this epoll batch without waiting for another event.
                                for (int j = 0; j < n || (drainEvents && head < length); j++)
                                {
                                    int id, slot;
                                    if (poller != null)
                                    {
                                        if (head == length)
                                        {
                                            long since = GetTimestamp();
                                            do
                                            {
                                                polls++;
                                                length = poller.Wait(events, 15_000_000, scratch);
                                                if (length == 0 && GetTimestamp() - since >= 15 * Frequency)
                                                    throw new TimeoutException("Missing WebSocket response");
                                            } while (length == 0);
                                            head = 0;
                                        }
                                        id = checked((int)events![head++]);
                                        slot = id - start;
                                        if (timestamps[slot] == 0) throw new IOException("Unsolicited WebSocket response");
                                    }
                                    else if (tailFirst)
                                    {
                                        // A full drain starts at slot zero. The final
                                        // group may be short. Skip silent slots below.
                                        (id, slot) = ArrivalBatch.TailFirst(start, end, offset, n, j);
                                    }
                                    else
                                    {
                                        id = offset - pending;
                                        if (id < start) id += end - start;
                                        slot = read;
                                    }
                                    if (!timed || !timedIdle || id % 1024 != 0)
                                    {
                                        trace.Enter(Phase.Verify, GetTimestamp());
#if RILL_RX_CLOCK
                                        long entered = GetTimestamp();
                                        ReceiveClock sample = default;
#endif
                                        if (partial != null)
                                        {
                                            if (!partial[slot].TryRead(peers[id]))
                                            {
                                                // Preserve the timestamp, socket credit and partial
                                                // bytes. Only a verified reply counts against n.
                                                j--;
                                                continue;
                                            }
                                        }
                                        else if (probe)
                                        {
                                            if (!(elastic ? peers[id].VerifyHead(reply, ref received, true) : peers[id].TryVerify()))
                                            {
                                                trace.Enter(Phase.Other, GetTimestamp());
                                                if (timed) empty++;
                                                return false;
                                            }
                                            if (timed) hits++;
                                        }
                                        else if (io != null) io.Verify(peers[id]);
                                        else if (received != 0) peers[id].VerifyHead(reply, ref received, false);
                                        else if (probes == 0)
                                        {
#if RILL_RX_CLOCK
                                            sample = ReceiveClock.Verify(peers[id]);
#elif RILL_REPLY_WAITS
                                            replyWaits.Verify(peers[id], first);
                                            first = false;
#else
                                            peers[id].Verify();
#endif
                                        }
                                        else
                                        {
                                            int failed = peers[id].ProbeAndVerify(probes);
                                            misses += failed;
                                            if (failed == probes) waits++;
                                        }
                                        if (timed)
                                        {
                                            long now = GetTimestamp();
                                            trace.Enter(Phase.Other, now);
                                            h.Add(now - timestamps[slot]);
                                            if (paced)
                                            {
#if RILL_PACE_TIMELINE
                                                checkedReplies.Observe(now, completionsInWindow);
#endif
                                                if (now < stop) completionsInWindow++;
                                                long elapsedTicks = now - targets[slot];
#if RILL_RECOVERY
                                                if (origin == startTime)
                                                    recovery.Observe(targets[slot] - origin, timestamps[slot] - origin,
                                                        now - origin, halfMillisecond, gated);
#endif
#if RILL_REFILL_TRACE
                                                refills.Observe(targets[slot], timestamps[slot], now, halfMillisecond);
#endif
#if RILL_ARRIVALS
                                                long arrived = records.Read(originalId![id], peers[id].ExpectedSequence);
                                                stages.Observe(targets[slot], timestamps[slot], arrived, now);
#if RILL_RX_CLOCK
                                                stages.Replies.Observe(in sample, targets[slot], arrived, entered, now);
#endif
#endif
                                                due!.Add(elapsedTicks);
                                                // Attribute both intervals of the SAME late update.
                                                // Independent percentiles cannot be subtracted.
                                                if (elapsedTicks >= halfMillisecond)
                                                {
                                                    late++;
                                                    beforeSend += timestamps[slot] - targets[slot];
                                                    afterSend += now - timestamps[slot];
                                                }
                                            }
                                            counts[id]++;
                                        }
                                        else trace.Enter(Phase.Other, GetTimestamp());
                                    }
                                    if (readyFirst) timestamps[slot] = 0;
                                    if (++read == window) read = 0;
                                    pending--;
                                }
                                return true;
                            }
                        }

                        trace.Prepare();
                        Drive(false, 0, primeAt, 0);
                        if (poller != null && timedIdle)
                            for (int id = start; id < end; id++)
                                if (id % 1024 == 0) poller.Disarm(peers[id].Fd, false);
                        if (prime)
                        {
                            // Exercise real arrivals and final drain on the same sockets.
                            // Exclude the primer from every measured counter and deadline.
                            Drive(true, primeAt, until, primer);
                            if (h.Count != lag!.Count || h.Count != due!.Count || received != 0)
                                throw new IOException("Incomplete paced warm-up");
                            Interlocked.Add(ref primed, h.Count);
                            h.Reset();
                            lag.Reset();
                            due.Reset();
                            split?.Reset();
#if RILL_ARRIVALS
                            stages.Reset();
#endif
                            Array.Clear(counts, start, end - start);
                            starts = completionsInWindow = hits = empty = 0;
                            late = beforeSend = afterSend = 0;
                        }
                        trace.Prepare();
                        polls = misses = waits = 0;
#if RILL_REPLY_WAITS
                        replyWaits = default;
#endif
                        workCpu = 0;
                        expandedGroups = expandedUpdates = 0;
#if RILL_REFILL_TRACE
                        refills = default;
#endif
                        io?.Reset();
                        if (lanes) _ = SenderCpu.Now();
                        if (runtime) _ = DriverRuntime.Sender();
                        ready.Signal();
                        signalled = true;
                        go.Wait();
                        if (Volatile.Read(ref failure) != null || deadline == 0) return;
                        var senderStart = runtime ? DriverRuntime.Sender() : default;
                        long cpu = lanes ? SenderCpu.Now() : 0;
                        Drive(true, startTime, deadline, (long)rate * seconds);
                        if (lanes) cpu = SenderCpu.Now() - cpu;
                        var senderEnd = runtime ? DriverRuntime.Sender() : default;
                        trace.Enter(Phase.Other, GetTimestamp());
                        // Capture /proc before any generator exits. Histogram
                        // merging happens after the last verified response.
                        completed = true;
                        finished.Signal();
                        sampled.Wait();
                        lock (histogram)
                        {
                            if (runtime) senderEnd.Report(in senderStart, lane);
                            io?.Report(lane, h.Count);
                            trace.Report(lane);
#if RILL_HANDOFFS
                            groups?.Report(startTime, deadline, h.Count);
#endif
                            if (catchUp)
                                Console.Error.WriteLine($"CATCHUP,{lane},{expandedGroups},{expandedUpdates}");
#if RILL_RECOVERY
                            recovery.Report(lane);
#endif
#if RILL_REFILL_TRACE
                            refills.Report(lane, h.Count, h.Count - lag!.Bins.Take(500).Sum(), late);
#endif
#if RILL_REPLY_WAITS
                            replyWaits.Report(lane, h.Count);
#endif
#if RILL_ARRIVALS
                            arrivals.Merge(stages);
#endif
                            split?.Report();
                            if (workNs != 0)
                            {
                                if (workCpu < h.Count * workNs || workCpu > cpu)
                                    throw new IOException("Invalid client work accounting");
                                Console.Error.WriteLine($"WORK,{lane},{h.Count},{workNs},{workCpu}");
                            }
                            // Compute the individual percentiles after all senders
                            // finish. No extra clock reads inside the send loop.
                            if (lanes)
                                Console.Error.WriteLine(string.Join(",", "LANE", lane, h.Count, starts,
                                    completionsInWindow, cpu, lag!.P(990), h.P(990), due!.P(990),
                                    h.Count - lag.Bins.Take(500).Sum(), late, lag.Max, due.Max));
#if RILL_PACE_TIMELINE
                            sent.Report("sent", lane, firstLag, starts);
                            checkedReplies.Report("verified", lane, firstLag, completionsInWindow);
#endif
                            lateCount += late;
                            lateDispatch = checked(lateDispatch + beforeSend);
                            lateAfter = checked(lateAfter + afterSend);
                            dispatched += starts;
                            verified += completionsInWindow;
                            earlyReads += hits;
                            earlyEmpty += empty;
                            clientPolls += polls;
                            emptyReads += misses;
                            fallbacks += waits;
                            histogram.Merge(h);
                            if (rate > 0) { scheduled.Merge(due!); dispatch.Merge(lag!); }
                        }
                    }
                    catch (Exception ex) { Interlocked.CompareExchange(ref failure, ex, null); }
                    finally
                    {
                        if (!signalled) ready.Signal();
                        if (!completed) finished.Signal();
                    }
                }) { Name = $"Generator {lane}" };
                thread.Start();
                threads.Add(thread);
            }
            ready.Wait();
            if (runtime) _ = DriverRuntime.Process();
            if (failure != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(failure);
            // All senders are parked. A final pooled claim can extend past
            // the primer's limit, so start the measurement at ordinal zero.
            if (primed != primer) throw new IOException("Warm-up reply count mismatch");
            nextArrival = -1;
            if (prime) Console.Error.WriteLine($"PRIMED,{primed}");
            var silent = new long[timedIdle ? clients / 1024 : 0];
            for (int i = 0; i < silent.Length; i++)
            {
                silent[i] = GetTimestamp();
                peers[i * 1024].Update(0);
                peers[i * 1024].Verify();
            }
            var tcp = details && Environment.GetEnvironmentVariable("RILL_WS_TCPINFO") == "1"
                ? TcpSegments.Capture(peers, timedIdle) : null;
            if (managed) server.Single.ManagedSample();
            var first = managed ? server.Single.ManagedSample() : null;
            var serverSwitches = details ? Switches.Capture(server.Pids) : null;
            var clientSwitches = details ? Switches.Capture(client.Id) : null;
            // An explicit CPU opts into the one-worker isolation check.
            // Take both snapshots outside the timed portion of the trial.
            int isolated = details ? int.Parse(Environment.GetEnvironmentVariable("RILL_WS_ISOLATED_CPU") ?? "-1") : -1;
            var serverTasks = isolated >= 0 ? RunQueue.Capture(server.Pids.Single(), isolated, true) : null;
            var clientTasks = isolated >= 0 ? RunQueue.Capture(client.Id, isolated, false) : null;
#if RILL_TIMING
            if (managed) server.Single.SetTiming(true);
            CallTiming.Start();
#endif
            bool profile = details && Environment.GetEnvironmentVariable("RILL_LEAF_US") != null;
            var guestStart = details ? GuestCpu() : null;
            gcProbe?.GcCheckpoint();
            var before = server.Sample();
            var throttled = details ? Throttled() : null;
            var clientStart = client.TotalProcessorTime;
            var clientUser = client.UserProcessorTime;
            var serverUser = server.UserCpu;
            var runtimeStart = runtime ? DriverRuntime.Process() : default;
            startTime = GetTimestamp();
            deadline = startTime + seconds * Frequency;
            go.Set();
            Console.Error.WriteLine($"MEASURE {string.Join(',', server.Pids)} {engine} {clients} {seconds}");
            if (profile) Console.Error.WriteLine($"WINDOW {startTime} {deadline} {Frequency}");
            Span<byte> one = stackalloc byte[1];
            for (int i = 0; i < silent.Length; i++)
            {
                if (Native.Read(peers[i * 1024].Fd, one) != 0 || GetElapsedTime(silent[i]).TotalMilliseconds < idleMs)
                    throw new IOException("Expected idle EOF after deadline");
            }
            finished.Wait();
            double elapsed = GetElapsedTime(startTime).TotalSeconds;
            var runtimeEnd = runtime ? DriverRuntime.Process() : default;
            client.Refresh();
            double clientCpu = (client.TotalProcessorTime - clientStart).TotalSeconds;
            var after = server.Sample();
            double clientUserSeconds = (client.UserProcessorTime - clientUser).TotalSeconds;
            double serverUserSeconds = (server.UserCpu - serverUser).TotalSeconds;
            double? throttledMs = details ? (Throttled() - throttled) / 1000.0 : null;
            double? stealPct = null;
            if (guestStart is { } a && GuestCpu() is { } b && b.Total > a.Total && b.Stolen >= a.Stolen)
                stealPct = 100.0 * (b.Stolen - a.Stolen) / (b.Total - a.Total);
            var serverDelta = Switches.Delta(server.Pids, serverSwitches);
            var clientDelta = Switches.Delta([client.Id], clientSwitches);
            if (isolated >= 0)
            {
                RunQueue.Report(server.Pids.Single(), isolated, true, serverTasks!);
                RunQueue.Report(client.Id, isolated, false, clientTasks!);
            }
            gcProbe?.GcCheckpoint(); // verified tail, connections still open
#if RILL_TIMING
            CallTiming.Stop();
            if (managed) server.Single.SetTiming(false);
#endif
            sampled.Set();
            if (runtime) runtimeEnd.Report(in runtimeStart);
            foreach (var thread in threads) thread.Join();
#if RILL_TIMING
            CallTiming.Report("client");
#endif
            var last = managed ? server.Single.ManagedSample() : null;
            if (failure != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(failure);
            long ops = histogram.Count;
            if (tcp != null) TcpSegments.Report(peers, timedIdle, tcp, counts);
#if RILL_ARRIVALS
            arrivals.Report(ops, lateCount, lateDispatch, lateAfter);
#endif
            if (first != null && last != null &&
                (first.Stats.Active != clients || last.Stats.Active != clients - silent.Length ||
                 last.Stats.Faults != 0 || last.Stats.Rejected != 0 ||
                 last.Stats.ReadBytes - first.Stats.ReadBytes != ops * 22 ||
                 last.Stats.WrittenBytes - first.Stats.WrittenBytes != ops * 18))
                throw new IOException($"Unexpected server counters {first.Stats} -> {last.Stats}");
            int least = int.MaxValue;
            for (int i = 0; i < clients; i++)
            {
                if (timedIdle && i % 1024 == 0) continue;
                least = Math.Min(least, counts[i]);
                peers[i].Update(1);
                peers[i].Verify();
                peers[i].Goodbye();
            }
            double cpu = (after.Cpu - before.Cpu) / 1e7;
            if (least <= 0 || ops != counts.Sum(v => (long)v) || cpu <= 0 || clientCpu <= 0 ||
                (rate > 0 && (ops != (long)rate * seconds || scheduled.Count != ops || dispatch.Count != ops)))
                throw new IOException("Incomplete workload");
            // The first 500 bins cover [0,500) microseconds. A late
            // dispatch necessarily misses the same end-to-end objective.
            long dispatchMiss = ops - dispatch.Bins.Take(500).Sum();
            long scheduledMiss = ops - scheduled.Bins.Take(500).Sum();
            if (rate > 0 && (verified > dispatched || dispatched > ops ||
                dispatched - verified > (long)senders * window || earlyReads > ops ||
                dispatchMiss > scheduledMiss || scheduledMiss > ops ||
                lateCount != scheduledMiss || lateDispatch < 0 || lateAfter < 0 ||
                (Int128)lateDispatch + lateAfter < (Int128)lateCount * halfMillisecond))
                throw new IOException("Invalid paced workload counters");
            string row = string.Join(",", engine, run, clients, elapsed, ops, silent.Length, ops / elapsed,
                cpu, cpu * 1e6 / ops, histogram.P(500), histogram.P(990), histogram.P(999), histogram.Max,
                histogram.Missed, least, counts.Max(), before.Rss / 1048576d, after.Rss / 1048576d,
                last?.Alloc - first?.Alloc, last?.Gen0 - first?.Gen0);
            if (details) row += "," + string.Join(",", workers, senders, window, refill, masks,
                clientCpu / elapsed, cpu / elapsed, clientCpu * 1e6 / ops,
                last?.Stats.Turns - first?.Stats.Turns, last?.Stats.Polls - first?.Stats.Polls,
                last?.Stats.WouldBlock - first?.Stats.WouldBlock, throttledMs, rate,
                rate > 0 ? scheduled.P(990) : null, rate > 0 ? dispatch.P(990) : null,
                idleMs, ordering, serverDelta?.Voluntary, serverDelta?.Involuntary, clientDelta?.Voluntary, clientDelta?.Involuntary,
                clientUserSeconds, serverUserSeconds, last?.Stats.Arms - first?.Stats.Arms, last?.Stats.Steals - first?.Stats.Steals,
                completions, readyFirst ? clientPolls : null, last?.Events - first?.Events, last?.Repeats - first?.Repeats,
                probes, emptyReads, fallbacks, rate == 0 ? "unpaced" : pacing,
                rate > 0 ? dispatched : null, rate > 0 ? verified : null,
                rate > 0 ? dispatchMiss : null, rate > 0 ? scheduledMiss : null, earlyReads, earlyEmpty, stealPct,
                rate > 0 ? (double)lateDispatch / Frequency : null,
                rate > 0 ? (double)lateAfter / Frequency : null);
            Console.WriteLine(row);
        }
        finally
        {
            go.Set();
            sampled.Set();
            foreach (var thread in threads) thread.Join();
            foreach (var p in peers) p.Dispose();
        }
    }
}
