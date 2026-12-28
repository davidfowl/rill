# What reaches Linux on a Rill connection?

The largest repeatable savings were at admission and while a connection was quiet. A 4,096-connection loopback trace eliminated **8,184 server calls** and **4,096 client calls** during setup. With the connections idle, the median number of completed epoll timeouts in 3.25 seconds fell from **633 to 15**. The steady counter path still needs one receive and one send per update.

[Before](../benchmarks/results/syscalls/before/calls.csv) · [After admission changes](../benchmarks/results/syscalls/admission/calls.csv) · [All three workloads](../benchmarks/results/syscalls/runtime/calls.csv) · [Idle trials](../benchmarks/results/syscalls/idle/summary.md)

## Admission

The client opens 4,096 connections serially, upgrades to WebSocket, checks a stateful update and eventually verifies a second update and the close handshake. For the setup trace alone, idle expiry is disabled. Stopping threads for each setup syscall can make admission outlast the normal three-second deadline. These are counts from the two traces on EPYC, independent of the timing experiment.

| Call | Original | New | What changed |
|---|---:|---:|---|
| Server `setsockopt(TCP_NODELAY)` | 4,096 | 1 | Configure the listener before accepting. Linux children inherit the setting. |
| Listener `epoll_ctl(EPOLL_CTL_MOD)` | 4,089 | 0 | One acceptor owns a persistent level-triggered registration. |
| Successful `accept4` | 4,096 | 4,096 | Create nonblocking, close-on-exec streams atomically. |
| `accept4` returning `EAGAIN` | 4,089 | 4,089 | The acceptor drains the backlog until empty. |
| Client `fcntl(F_SETFD, FD_CLOEXEC)` on TCP streams | 4,096 | 0 | Request `SOCK_CLOEXEC` in `socket`. Keep the benchmark peer blocking. |

A batch of queued connections can amortize a rearm across several accepts. The 4,089 figure depends on the arrival pattern. The final empty accept lets the loop keep draining bursts without going back through epoll after every success. A retryable network error can interrupt that drain. Level readiness lets the next wait report any backlog still present.

The [x64 Native AOT listing](../benchmarks/results/syscalls/admission/accept.asm) shows the flags `0x80800`, a call to the `accept4` stub at `ef420`, a check against −1 and a direct return on success. The [live probe](../tests/Rill.Tests/InlineTests.cs) checks the accepted stream through the protocol's borrowed handle. macOS and Windows still configure each accepted socket separately.

### Time per admitted stream

Each timing run rotates three implementations across 128 batches of 16 connections after 16 warm-up batches. Handshakes finish before the clock starts. Each descriptor is checked for nonblocking mode, close-on-exec and TCP_NODELAY after timing. The experiment isolates the accept and setup calls. The listener event loop and the load generator are outside that interval. No tracer is attached.

| Linux host | accept + fcntl + ioctl + option | accept4 + option | accept4 with inheritance | Saving over accept4 + option |
|---|---:|---:|---:|---:|
| [EPYC 9V74](../benchmarks/results/syscalls/epyc/summary.md) | 1.278 µs | 1.012 µs | 0.867 µs | 14% |
| [Xeon Platinum 8573C](../benchmarks/results/syscalls/x64/summary.md) | 1.590 µs | 1.219 µs | 0.933 µs | 23% |
| [Neoverse N2](../benchmarks/results/syscalls/arm64/summary.md) | 2.206 µs | 1.669 µs | 1.346 µs | 19% |

These are medians of three run medians. The EPYC timing process used CPU 4. The hosted timing processes used the default CPU mask. Each comparison is within one machine.

## The hot path

Each row below comes from a separate one-second `strace -ff` attachment to the optimized Native AOT process with two workers. The client ran a four-second saturation trial and checked the responses through the tail. The tracer starts after the measurement signal. It can detach in the middle of a call or between a receive and its reply. The [counts](../benchmarks/results/syscalls/runtime/calls.csv) keep incomplete calls separate. The client gets its own trial. No payload contents were retained.

| Workload | Server receives | Server sends | Bytes received → sent per completed call |
|---|---:|---:|---:|
| Stateful WebSocket | 8,695 | 8,693 | 22 → 18 |
| Ordinary HTTP, 1 MiB body | 3,479 | 3,479 | 41 → 1,048,660 |
| Pipeline of 16 Redis GETs | 13,561 | 13,559 | 352 → 1,136 |

All completed server sends in these samples transferred the full requested range. The trace shows `recvfrom` and `sendto(..., MSG_NOSIGNAL, NULL, 0)` because those are the Linux syscalls behind libc's connected `recv` and `send`. No worker changed its epoll interest during these samples. The independently traced HTTP client made 1,997 partial receives and 1,733 receives that filled the remaining destination. TCP preserves byte order and can split a write across reads. Slow readers can also force a short server write. The [backpressure test](polling.md#write-readiness-can-keep-an-idle-worker-busy) still exercises that path.

The shared parser uses a 512-byte input limit and a 2 MiB quantum. These figures apply to the matched workload, including its 84-byte HTTP header and pipelined Redis requests. The [C# samples](../samples/README.md) use separate application code. Tracing changes readiness batch sizes and cost. The counts above cannot be used as rates or as an estimate of untraced kernel CPU. During this final trace the local Autobahn client was also active against a separate server.

## Sleeping without polling every 25 ms

A quiet listener was waking roughly forty times a second. Each non-stealing epoll worker had the same 25 ms cap. Rill already signals its eventfd when a protocol connection arrives or an earlier timer is posted. Shutdown now sets the stop flag and signals the listener and workers. They can sleep until the next deadline with a one-second fallback. Work stealing retains the two-millisecond search interval. macOS, Windows and experimental io_uring worker waits are unchanged.

The [model](../model/IdleWake.tla) checks the interval after reading the eventfd and before deciding to sleep. A producer can coalesce into the old wake until the owner resets its pending bit. Resetting it after checking the queue would lose a wake. TLC checked 279 distinct states and rejected that deliberate error. The [Linux regression](../tests/Rill.Tests/InlineTests.cs) posts 128 callbacks from concurrent producers over two sleeping workers, then stops the server with outstanding distant deadlines. It covers the heap and wheel.

In [three trials per version and measurement mode](../benchmarks/results/syscalls/idle/idle.csv), four workers and one listener served 4,096 WebSockets with five-minute deadlines. Every connection returned the expected counter before and after five seconds of silence. The middle 3.25 seconds were observed either through strace or through process and thread counters.

| Median | Previous | Explicit wake |
|---|---:|---:|
| Traced epoll timeouts | 633 | 15 |
| Untraced voluntary switches | 650 | 15 |
| Untraced process CPU ticks at 100 Hz | 2 | 0 |
| Process RSS before the passive interval | 4.67 MiB | 4.67 MiB |

This is a 97.6% drop in completed timeouts. A zero tick delta means CPU use was below the resolution of this sample. Both builds use the same matched protocol with the Nettle handshake. These RSS measurements do not cover the kernel socket buffers or the default C# sample's cryptography provider.

## Client headroom and TCP accounting

The [placement trials](https://github.com/davidfowl/rill/actions/runs/52212766921) used the [admission revision](https://github.com/davidfowl/rill/commit/f37aa6585a303a88cdb35d704c1912372b114eff) before the idle change. Two senders and two workers ran under SCHED_BATCH with disjoint logical CPU masks. Each row below is the median verified rate **before the four-second cutoff** at a 315K/s offer. Verification, CPU and latency measurement continue through the final reply.

| Rill, k updates/s | Global shuffle, server chooses placement | Global shuffle, threads pinned | One worker per sender | Worker assignment reversed |
|---|---:|---:|---:|---:|
| EPYC | 223.518 | 217.272 | 241.752 | 250.423 |
| Xeon | 210.662 | 211.094 | 232.792 | 229.895 |
| N2 | 189.418 | 196.112 | 206.764 | 207.286 |

Each sender claims groups of 16 scheduled arrivals and drains its FIFO. The direct and reverse cases shuffle sessions within an admission partition. Pinning alone left each sender touching both workers. Partitioning helped on all three machines. Swapping those workers had a smaller and inconsistent effect. On EPYC the direct pairs share a guest-reported L2. On Xeon the two client threads share one core and the two workers share the other. N2 exposes four separate cores. A direct pair does not imply a common cache.

No disjoint configuration in this study demonstrated the required 300K/s, 4.5 µs CPU and 500 µs scheduled p99 together, including the 360K/s reserve trials. On Xeon, for example, Rill's direct case had 99 µs p99 after dispatch while p99 from scheduled arrival reached 1.400 seconds. The sender can be delayed waiting for earlier replies. A low send-to-verification number alone cannot establish independent client capacity.

The separate `info315` trials read [TCP_INFO](../benchmarks/Rill.Benchmarks/TcpSegments.cs) on each active client socket while senders were parked before the trial and after the tail drained. Four deliberate idle expirations are excluded. Each stream must reconcile 22 request bytes and 18 reply bytes per update after subtracting retransmitted bytes. Across nine trials and 11.34 million verified exchanges the clients recorded one retransmitted segment. Eight trials had exactly one data segment in each direction per update. The remaining EPYC trial recorded 219 extra incoming data segments. All nine had zero reported receive-window and send-buffer limited time on the client. Segment counters do not distinguish every ACK, retransmission or kernel scheduling cost. These samples offer little evidence for a large gain from changing ACK policy.

## Reproduce

Use the [matched dependencies and Nettle build](verification.md#reproduce) and publish the speed-optimized AOT host with `RILL_REUSE_OUTPUT`. Run each experiment separately on Linux. The trace scripts need strace and permission to trace the benchmark's child processes. Raw per-thread output stays in the ignored artifacts directory.

```sh
bash scripts/trace-websockets.sh --all
bash scripts/idle-waits.sh
FOUR_CPUS=0,1,2,3 bash scripts/compare-verification.sh segments
```

The first script takes a setup trace and independent server and client traces. Without `--all` it only traces WebSockets. The second builds the earlier server and the requested revision from Git and rotates the order of the two versions. Set `IDLE_VERSION=f55f602887c46ee313ce017b9b366c0fb68dab34` for the archived comparison. For the third, select two client CPUs followed by two server CPUs. EPYC used `0,2,1,3`. Both hosted runs used `0,1,2,3`. The Linux workflow offers `segments` under WebSocket arrival schedules.

The [raw pressure, TCP and admission records](../benchmarks/results/syscalls) include every repetition. The local driver was edited during the run, interrupting report generation after the last row. The report was generated separately from the 66 completed trials. The admission samples on that host came from a separate invocation of the same poller study. Use `node scripts/segments-report.mjs DIRECTORY` or `node scripts/idle-waits-report.mjs DIRECTORY` to validate and regenerate a summary.
