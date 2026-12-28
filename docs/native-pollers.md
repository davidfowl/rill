# What the native wait costs Rill

**The first change to test depends on the OS.** Windows needs a signal that reaches the blocked native wait. On macOS the first candidate is a real no-wait poll. On Linux the clearest admission improvement is atomic socket setup. None of these measurements establish faster application throughput.

[Linux](#linux) · [macOS](#macos) · [Windows](#windows) · [Method and raw samples](#method-and-raw-samples) · [Scheduler invariants](polling.md)

| Experiment | Original path | Control | What the numbers cover |
|---|---:|---:|---|
| Windows, scheduler wake with 512 sockets | 15,292 µs | 15.2 µs | Return from WSAPoll versus a posted IOCP packet |
| macOS, empty queue | 25.21 µs | 0.33 µs | Zero timespec on kevent versus explicit immediate kevent64 |
| macOS, 64 readable sockets | 0.612 µs | 0.338 µs | Time per one-shot rearm including the wait, separate calls versus a changelist |
| Linux, 16 queued connections | 3.97 µs | 2.91 µs | Time per accept including socket configuration, accept followed by configuration versus accept4 |

These are medians from the [repeat run](https://github.com/davidfowl/rill/actions/runs/52170703094). Each row compares two methods on the same VM. The OSes used different hardware. The controls live in the benchmark project. The library still uses its existing pollers.

## Linux

### Separate admission from steady-state work

[Rill on Linux](../src/Rill/Native.cs) now creates the listener with `SOCK_NONBLOCK | SOCK_CLOEXEC` and passes those flags to `accept4` for every accepted stream. Linux does not inherit the listener's nonblocking mode on accept. Atomic setup avoids two system calls per stream and closes the interval in which a concurrent exec could inherit the descriptor. The original study set `TCP_NODELAY` on each child. Rill now sets it once on the Linux listener so each child inherits the option. [Go](https://github.com/golang/go/blob/go1.25.0/src/internal/poll/sock_cloexec.go#L14-L22) and [libuv](https://github.com/libuv/libuv/blob/v1.51.0/src/unix/core.c#L559-L584) pass both descriptor flags to accept4. [.NET](https://github.com/dotnet/runtime/blob/v10.0.0/src/native/libs/System.Native/pal_networking.c#L1716-L1733) uses the atomic close-on-exec flag where available.

The [control](../benchmarks/Rill.Benchmarks/PollerStudy.Unix.cs) kept TCP_NODELAY in both paths and checked all three properties after every batch. The median in the initial run fell from 1.675 to 1.304 µs per socket. The repeat fell from 3.966 to 2.914 µs. This matters for short-lived connections. On the [stateful workload](arm64.md), admission happens before the throughput clock starts.

After moving the new path into the library, the [admission run](https://github.com/davidfowl/rill/actions/runs/52187264146) compared it with a benchmark-only copy of the separate setup. Each sample averages 16 queued accepts. Each row gives the median of three run medians, with 128 measured samples per run. The two methods alternate within each run. All three rounds favored atomic setup on both machines.

| Linux host | Separate setup µs | Library µs | Reduction |
|---|---:|---:|---:|
| [x64](../benchmarks/results/pollers/admission/x64/summary.md) | 3.774 | 3.011 | 20.2% |
| [Arm64](../benchmarks/results/pollers/admission/arm64/summary.md) | 2.217 | 1.635 | 26.3% |

Linux can surface pending network errors from a new connection at accept time. [AcceptLoop](../src/Rill/Server.cs) rearms the listener on would-block, interruption, aborted or reset connections and the pending network errors in the [Linux manual](https://github.com/mkerrisk/man-pages/blob/man-pages-5.13/man2/accept.2#L183-L205). The [tests](../tests/Rill.Tests/InlineTests.cs) check the flags, exercise an empty listener and test the error classification directly. They do not inject every kernel fault. Descriptor exhaustion still stops the server.

Further work on overload handling remains.

- Count failed admissions by reason and bound the rate of repeated retries.
- For EMFILE or ENFILE, keep current sessions alive and back off acceptance. [nginx](https://github.com/nginx/nginx/blob/release-1.28.0/src/event/ngx_event_accept.c#L112-L130) disables admission and can schedule a retry. [libuv](https://github.com/libuv/libuv/blob/v1.51.0/src/unix/stream.c#L473-L497) documents why a spare descriptor alone is unreliable in a multithreaded process.
- Test with a low descriptor limit in a child process. Verify that established sessions and timers keep progressing, the accept thread stays bounded and new connections succeed after descriptors return.

### What to measure on established connections

With 512 idle sockets, a zero-timeout [Rill epoll wait](../src/Rill/Poller.cs#L83-L115) took 0.244 and 0.480 µs on the two hosts. In the repeat, one idle socket took 0.377 µs. This does not identify the main cost of active WebSockets. For that, measure calls and CPU per verified update with [separate CPU budgets](arm64.md#six-transports-with-separate-cpu-masks).

| Source | Quirk | Implication for Rill |
|---|---|---|
| [Seastar](https://github.com/scylladb/seastar/blob/seastar-25.05.0/src/core/reactor_backend.cc#L871-L895) and [Netty](https://github.com/netty/netty/blob/netty-4.1.127.Final/transport-classes-epoll/src/main/java/io/netty/channel/epoll/EpollEventLoop.java#L485-L509) | An error or hangup can accompany readable data. Both arrange I/O attempts that determine the actual outcome. | Keep the final read and pending response on half-close. Dropping on a hangup flag alone can lose the last request. |
| [Boost.Asio](https://github.com/boostorg/asio/blob/boost-1.88.0/include/boost/asio/detail/impl/epoll_reactor.ipp#L276-L299) | An operation can run immediately when no earlier operation of its kind is queued. The reactor can suppress more speculative calls after exhaustion. | Rill already attempts output immediately. Measure an extra read only when useful input is likely. Count EAGAIN, fairness and scheduled latency, especially with one outstanding update per socket. |
| [Tokio](https://github.com/tokio-rs/tokio/blob/tokio-1.48.0/tokio/src/runtime/io/scheduled_io.rs#L214-L223) | An old consumer cannot clear a newer readiness update. [Closed states persist](https://github.com/tokio-rs/tokio/blob/tokio-1.48.0/tokio/src/runtime/io/scheduled_io.rs#L359-L364). | Rill’s [generation](../src/Rill/Connections.cs#L54-L73) protects slot reuse. That alone cannot protect two observations within the same connection lifetime. Keep [exclusive dispatch and repeat handling](../src/Rill/Scheduler.cs#L59-L102) if caching readiness. |
| [OpenJDK](https://github.com/openjdk/jdk/blob/jdk-21+35/src/java.base/linux/classes/sun/nio/ch/EPollSelectorImpl.java#L252-L272) | Interrupts are coalesced through eventfd and reset under synchronization. | Rill already coalesces eventfd writes. The queue holds the work. Exercise publication racing with the drain, including more than 64 admissions and an earlier timer. |

Rill's optional [io_uring adapter](../src/Rill/PollRing.cs) submits single-shot poll operations. The connection protocol [requires synchronous disarm](../src/Rill/Server.cs#L73-L77). A [cancel completion](https://github.com/axboe/liburing/blob/liburing-2.8/man/io_uring_prep_cancel.3#L98-L120) can report EALREADY while the target still owes a completion. A [multishot poll](https://github.com/axboe/liburing/blob/liburing-2.8/man/io_uring_prep_poll_add.3#L36-L47) can also deliver several events before its final completion. Before exposing either to connection callbacks, model distinct operation identities and keep their storage alive through retirement. No io_uring performance result is inferred from epoll.

## macOS

### A zero interval can still take the wait path

The [worker](../src/Rill/Scheduler.cs#L179-L209) requests a zero-timeout poll when runnable work remains and the turn budget calls for another readiness check. [Kqueue.Wait](../src/Rill/Poller.cs#L124-L161) passes a zero-valued timespec. On both Apple Arm64 runners the explicit flag was much faster when no event was ready.

| Empty native wait | Initial µs | Repeat µs |
|---|---:|---:|
| kevent, zero timespec | 21.803 | 25.207 |
| kevent64, zero timespec | 21.739 | 25.218 |
| kevent64, KEVENT_FLAG_IMMEDIATE | 0.296 | 0.327 |

Changing the ABI alone did little. The [Darwin manual](https://github.com/apple-oss-distributions/xnu/blob/xnu-11215.81.4/bsd/man/man2/kqueue.2#L174-L196) describes both forms of polling. The [XNU entry path](https://github.com/apple-oss-distributions/xnu/blob/xnu-11215.81.4/bsd/kern/kern_event.c#L8513-L8525) can skip computing the deadline with the immediate flag. The [scan loop](https://github.com/apple-oss-distributions/xnu/blob/xnu-11215.81.4/bsd/kern/kern_event.c#L8021-L8048) returns directly for that flag before setting up a wait. This source describes a mechanism consistent with the timings. The hosted kernel was not traced.

**Candidate.** Use the [48-byte kevent64 layout](https://github.com/apple-oss-distributions/xnu/blob/xnu-11215.81.4/bsd/sys/event.h#L105-L113) consistently for a queue, with immediate mode only when the timeout is zero. Keep a real deadline on blocking waits. Test the user-event wake, partial writes, one-shot deletion, close with a pending timer, and a runnable connection beside an idle one. Measure the frequency of empty polls during real workloads before projecting a benefit.

### Batch only after defining failure handling

The second control keeps a byte readable on each of 64 sockets. Replacing 64 separate one-shot registrations and a wait with one changelist and wait reduced the per-filter median from 0.646 to 0.294 µs initially and 0.612 to 0.338 µs on repeat. Every returned cookie, descriptor and filter must match once. The control has no churn or concurrent cancellation.

[Netty](https://github.com/netty/netty/blob/netty-4.1.127.Final/transport-classes-kqueue/src/main/java/io/netty/channel/kqueue/KQueueEventLoop.java#L231-L257) passes accumulated changes into the wait. [SwiftNIO](https://github.com/apple/swift-nio/blob/2.81.0/Sources/NIOPosix/SelectorKqueue.swift#L285-L311) checks registration identity, errors and EOF. [Mio](https://github.com/tokio-rs/mio/blob/v1.0.4/src/sys/unix/selector/kqueue.rs#L293-L310) inspects per-change results. Darwin can report [change errors in the event array](https://github.com/apple-oss-distributions/xnu/blob/xnu-11215.81.4/bsd/man/man2/kqueue.2#L698-L715). With [EV_RECEIPT](https://github.com/apple-oss-distributions/xnu/blob/xnu-11215.81.4/bsd/man/man2/kqueue.2#L326-L339), even a successful change returns EV_ERROR with zero data. Registration results must never become protocol callbacks.

A queued change refers to a descriptor the OS may reuse. Revalidate the generation **before submission**, cancel unapplied changes on close and account for failures individually. Validating the cookie only on delivery is too late to prevent an old command from modifying a new socket. Keep one-shot semantics for this experiment. Moving to EV_CLEAR also changes the obligation to drain or explicitly reschedule.

## Windows

### The wake must reach the object being waited on

[WindowsPoll](../src/Rill/Poller.cs#L164-L215) pulses a managed monitor. This works while the socket set is empty. After taking a snapshot, the worker is in WSAPoll outside the lock. A monitor pulse cannot interrupt that native wait. Adding a connection or posting an earlier timer can therefore be much slower than receiving a byte on a socket already in the snapshot.

| Sockets | Empty scan µs | Rill wake µs | One byte µs | Posted IOCP wake µs |
|---:|---:|---:|---:|---:|
| 0 | 0.016 | 13.3 | — | 12.8 |
| 1 | 1.527 | 15,498.5 | 20.2 | 12.7 |
| 64 | 15.327 | 15,531.2 | 21.1 | 12.9 |
| 512 | 216.267 | 15,292.0 | 45.8 | 15.2 |

At 512 sockets the initial wake median was 15.03 ms and the repeat was 15.29 ms. Rill requests at most 2 ms in [WSAPoll](https://github.com/MicrosoftDocs/sdk-api/blob/docs/sdk-api-src/content/winsock2/nf-winsock2-wsapoll.md#L65-L82). The observed latency includes OS scheduling and the wait's return path. The experiment cannot attribute the delay to a particular host clock setting. No timer-resolution setting was changed. The idle scan also includes copying Rill’s descriptor table and entering the kernel.

The [IOCP control](../benchmarks/Rill.Benchmarks/PollerStudy.Windows.cs) associates the sockets with a port and [posts an explicit packet](https://github.com/MicrosoftDocs/sdk-api/blob/docs/sdk-api-src/content/ioapiset/nf-ioapiset-postqueuedcompletionstatus.md#L85-L96). It checks the key, byte count and pointer, then verifies the number of dequeued signals. There are **no pending receives or sends**. It measures a scheduler wake, without evidence for throughput, cancellation or memory costs of a full IOCP transport.

```mermaid
sequenceDiagram
    participant P as Producer
    participant Q as Worker queue
    participant K as Kernel wait
    participant W as Owning worker
    P->>Q: Publish work or an earlier deadline
    P->>K: Signal this worker if no wake is pending
    K-->>W: Wake packet or socket completion
    W->>Q: Clear pending flag and recheck queue
    W->>W: Check due timers and run bounded work
    W->>K: Wait only after checking for more work
```

**First prototype.** Give each worker a reserved wake socket in its existing poll set and coalesce writes. Exercise full send buffers, multiple simultaneous producers and close during wake. Measure whether the socket reduces admission and timer delay while retaining the current scan cost. Measure that cost separately at 4,096 idle connections before choosing whether to keep this intermediate design.

**Completion-based design.** Keep each worker's socket completions and control packets on the same port. Compare bounded completion batches with the current FIFO. A working port needs more than a new Wait implementation.

| Source | Constraint on the design |
|---|---|
| [Go’s wake packet](https://github.com/golang/go/blob/go1.25.0/src/runtime/netpoll_windows.go#L133-L144) and [forwarding](https://github.com/golang/go/blob/go1.25.0/src/runtime/netpoll_windows.go#L227-L233) | A nonblocking poller can consume another waiter’s wake on a shared port. Start with one owner per port or explicitly route wakes. Test earlier deadlines during a busy completion stream. |
| [Go’s timer path](https://github.com/golang/go/blob/go1.25.0/src/runtime/netpoll_windows.go#L170-L183) | A port dequeue timeout and a high-resolution timer are distinct. A prompt control packet does not guarantee a precise future deadline. |
| [.NET](https://github.com/dotnet/runtime/blob/v10.0.0/src/libraries/System.Private.CoreLib/src/System/Threading/PortableThreadPool.IO.Windows.cs#L242-L264) and [libuv](https://github.com/libuv/libuv/blob/v1.51.0/src/win/core.c#L459-L480) | Both can dequeue batches. Cap protocol turns and recheck timers before draining the next batch. Check individual completion status. |
| [.NET synchronous completions](https://github.com/dotnet/runtime/blob/v10.0.0/src/libraries/System.Net.Sockets/src/System/Net/Sockets/SocketAsyncEventArgs.Windows.cs#L142-L171) | A successful overlapped call may still owe a completion packet. Only retire inline when skip-on-success is actually enabled. Immediate failure other than pending has a different lifetime. |
| [CancelIoEx](https://github.com/MicrosoftDocs/sdk-api/blob/docs/sdk-api-src/content/ioapiset/nf-ioapiset-cancelioex.md#L83-L91) and [Go cancellation](https://github.com/golang/go/blob/go1.25.0/src/internal/poll/fd_windows.go#L197-L211) | The cancel request can race with success. Keep the operation, OVERLAPPED and backing memory alive until retirement. A stale generation can reject a callback but cannot release kernel-owned storage. |
| [libuv’s zero-length receive](https://github.com/libuv/libuv/blob/v1.51.0/src/win/tcp.c#L477-L510), [bounded drain](https://github.com/libuv/libuv/blob/v1.51.0/src/win/tcp.c#L1040-L1061) and [Kestrel’s wait-before-allocation option](https://github.com/dotnet/aspnetcore/blob/v10.0.0/src/Servers/Kestrel/Transport.Sockets/src/Internal/SocketConnection.cs#L139-L155) | Separate waiting for activity from renting an input buffer. Compare zero-byte notification followed by a bounded receive against a preposted payload buffer. Charge both outstanding operation state and payload memory to idle RSS. |
| [Mio on Windows](https://github.com/tokio-rs/mio/blob/v1.0.4/src/sys/windows/selector.rs#L116-L145) | Tokio’s readiness model can ride on AFD poll requests. Changing interest while a poll is outstanding can require canceling it and waiting for its completion before resubmitting. This is a different implementation from overlapped data I/O. |

Registered I/O adds another queue. [RIONotify](https://github.com/MicrosoftDocs/sdk-api/blob/docs/sdk-api-src/content/mswsock/nc-mswsock-lpfn_rionotify.md#L68-L78) signals that results are available. The application still needs to dequeue them. [Rill’s RIO probe](../benchmarks/Rill.Benchmarks/WindowsRioLab.cs) uses registered memory and a separate notification context. Its exchanges establish interoperability for the probe only. Before sharing registered buffers, extend the [ownership model](../model/README.md) with submission, cancellation, normal or canceled completion and buffer retirement.

## Method and raw samples

| Run | Linux x64 | macOS Arm64 | Windows x64 |
|---|---|---|---|
| [Initial](https://github.com/davidfowl/rill/actions/runs/52170493626) | [Results](../benchmarks/results/pollers/initial/linux/summary.md) | [Results](../benchmarks/results/pollers/initial/macos/summary.md) | [Results](../benchmarks/results/pollers/initial/windows/summary.md) |
| [Repeat](https://github.com/davidfowl/rill/actions/runs/52170703094) | [Results](../benchmarks/results/pollers/repeat/linux/summary.md) | [Results](../benchmarks/results/pollers/repeat/macos/summary.md) | [Results](../benchmarks/results/pollers/repeat/windows/summary.md) |

The [raw records](../benchmarks/results/pollers) retain each sample in Stopwatch ticks and the clock frequency in each manifest. Each job runs Release .NET 10 with JIT tiering disabled on a separate hosted runner. Each case has three rounds of 16 warm-up samples and 128 measured attempts. Round two reverses socket-count order. The report uses the middle of the three round medians. Its p99 pools retained samples and uses the nearest rank. For batched calls this is a percentile of per-operation **batch averages**. Host scheduling, timer resolution, background work and JIT mode can change results. Use the values to choose the next transport experiments.

The [wake probe](../benchmarks/Rill.Benchmarks/PollerStudy.cs) asks a helper thread to signal about 250 µs after the waiter starts an iteration. The clock runs from just before the signal or send through the return of Wait. The code cannot guarantee the worker has entered the kernel at that instant. An end timestamp before the signal or a socket wait without readiness counts as an early return. The probe drains late signals and verifies socket cookies and bytes before continuing. A scheduler wait that returns after the signal is timed even when it returned because of the timeout. This is the delay that matters to the caller. There are no protocol callbacks in these measurements.

The [Unix controls](../benchmarks/Rill.Benchmarks/PollerStudy.Unix.cs) alternate method order, prepare connected peers outside timing and verify descriptor flags or delivered events after timing. A [preliminary macOS run](https://github.com/davidfowl/rill/actions/runs/52170322988) stopped at setup when the first accept attempt returned no descriptor after connect. The exact errno was not recorded. Both complete runs allow bounded retries during setup. The second run adds the Windows IOCP control.

Run the manual **Native poller diagnostics** workflow, or run the following from Bash on a supported host with the .NET 11 SDK, Node and capacity for over 1,024 descriptors. Use the [workflow](../.github/workflows/poller-study.yml) for Windows shell handling.

```sh
dotnet build benchmarks/Rill.Benchmarks -c Release
mkdir -p artifacts/native
app=benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll
echo "revision=$(git rev-parse HEAD) sdk=$(dotnet --version) tiering=off" > artifacts/native/manifest.txt
DOTNET_TieredCompilation=0 dotnet "$app" poller-study > artifacts/native/run.txt
head -n 1 artifacts/native/run.txt >> artifacts/native/manifest.txt
tail -n +2 artifacts/native/run.txt > artifacts/native/samples.csv
node scripts/poller-report.mjs artifacts/native
```

CI regenerates the checked-in summaries and rejects missing cases, repeated rounds, incorrect batch sizes and missing samples. Timing is deliberately outside the pass criteria.
