# Connected-socket completions

On Windows, set `UseIocp` to give each worker an I/O completion port. On Linux, `UseIoUring` gives each worker a submission queue, completion queue and eventfd. Both are opt-in and work with the same protocol callbacks. Leaving both off selects epoll, WSAPoll or kqueue. The dedicated acceptor keeps the existing platform listener and hands admitted sockets to workers.

```csharp
var options = new Options
{
    Workers = 2,
    Policy = Scheduling.Balanced,
    ConnectionTimers = TimerIndex.HierarchicalWheel,
    UseIocp = OperatingSystem.IsWindows(),
    UseIoUring = OperatingSystem.IsLinux()
};
using var server = new Server<MyProtocol, MyState>(options);
```

The example explicitly requests io_uring on Linux. Ring setup needs a 64-bit x64 or Arm64 Linux host, permission to create rings, and the kernel's FAST_POLL and NODROP features. A missing feature or denied syscall fails startup. Containers may block `io_uring_setup` with `EPERM`. Requesting both backends or choosing an incompatible OS fails validation.

## Threads and the IOCP call path

Rill starts **one acceptor plus `Workers` dedicated event loops** per server. Automatic sizing uses `Environment.ProcessorCount` capped at eight workers. An explicit count can range from 1 through 128. Protocol callbacks, timer callbacks and I/O completions share those loops. A blocking callback can stall other connections assigned to that worker.

For ordinary IOCP the [acceptor](../src/Rill/Server.cs) uses WSAPoll and assigns new connections round-robin. Each worker has a private IOCP with a concurrency hint of one. Windows queues completion packets. Rill creates the threads that take them off the ports.

1. [The worker loop](../src/Rill/Scheduler.cs#L307-L326) calls `Poll.Wait` with zero timeout while runnable work exists. When idle it can wait until the next timer or wakeup.
2. [CompletionPoller.Wait](../src/Rill/CompletionPoller.cs#L98-L99) forwards to [IocpPoll.Receive](../src/Rill/IocpPoll.cs#L94-L128). It calls `GetQueuedCompletionStatusEx` for up to 64 entries, handles wakeups and publishes results for the corresponding connections.
3. During [shutdown](../src/Rill/Server.cs#L297-L315) the disposing thread joins the workers and [drains](../src/Rill/CompletionPoller.cs#L224-L228) any remaining completions through the same call.

### Observed thread counts

The [thread check](../benchmarks/Rill.Benchmarks/ThreadCensus.cs) samples the child server from a separate client process. It checks OS thread names and IDs across snapshots. The [Windows and Linux jobs](https://github.com/davidfowl/rill/actions/runs/52281704825) each exposed four logical processors and used .NET 11 JIT, Server GC, two Balanced workers and the timing wheel.

| Server | Rill threads | Process at startup | 1,024 idle | 4,096 idle | After 131,072 updates | After close |
|---|---:|---:|---:|---:|---:|---:|
| [Windows IOCP](../benchmarks/results/completions/iocp-threads.csv) | 3 | 15 | 15 | 15 | 15 | 15 |
| [Linux io_uring](../benchmarks/results/completions/io_uring-threads.csv) | 3 | 14 | 14 | 14 | 14 | 14 |

The total includes the main thread and runtime helpers. It depends on the host, GC and application. Snapshots can miss transient threads. The CPU columns are cumulative milliseconds. Over 32 verified updates on each of the 4,096 WebSockets, the Windows workers together used 1,156.25 ms and the whole process used 1,187.5 ms. The acceptor's counter was unchanged at the OS clock resolution. This diagnostic uses a single sender with 16 outstanding requests across different sockets. Its RSS includes the JIT and measurement code.

To repeat, build Release, set `RILL_IOCP=1` on Windows or `RILL_RING=1` on Linux and run `dotnet benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll threads 2`. The last argument sets the worker count.

## Ownership and scheduling

The diagram and read/write policy below describe IOCP and io_uring. [Registered I/O](windows-rio.md) posts every transfer, uses dedicated registered transmit pages and requires the home worker to run each turn.

```mermaid
flowchart LR
    A[Acceptor] --> H[Home worker]
    H --> Q[Runnable FIFO]
    Q --> T[Protocol turn]
    Q -. steal .-> T
    T -->|wait for input| R[Pinned receive cell]
    T -->|blocked output| W[Pinned send cell]
    R --> K[Home IOCP or ring]
    W --> K
    K -->|operation token| H
    D[Timer] --> H
    P[Admission or earlier deadline] -->|wake| K
```

* **Read.** By default a worker posts a receive for up to 64 bytes when it needs more input. A completion carries the actual count. The next turn copies that many bytes into connection input and preserves any part that does not fit yet. The same turn can drain additional data with nonblocking reads under the normal byte and frame budgets.
* **Write.** Try the ordinary nonblocking send first. When a write must wait, copy up to 64 bytes into a separate cell and submit it. Only completed bytes advance the pending range. Linux file-backed shared writes wait for `POLLOUT` and resume `sendfile`. The output borrow still lasts until `OnWritable` or `OnClose`.
* **Timers.** An expiry can run while a receive is parked. A timer can send a heartbeat without canceling that receive. A completed read can wait behind output or paused reads. A thief publishes back to the home queue, and the home worker alone dequeues native packets.
* **Close.** Abort discards application output. A submitted operation can still complete successfully. Retirement waits for both original targets before recycling the connection. During server shutdown, all issuing threads join first. After closing sockets, the server drains the remaining targets before releasing pins.

[CompletionPoller](../src/Rill/CompletionPoller.cs) keeps an operation token separate from the connection's generation cookie. The token identifies a slot, direction and submission generation. Read and write pages are allocated independently in groups of 64 cells. A page keeps its high-water allocation until server disposal. This design pays for a small copy and pinned state per active page while avoiding a separate 4 KiB receive rental for each waiting connection. The 64-byte transfer is a starting policy. It does not limit frame size.

The [Windows backend](../src/Rill/IocpPoll.cs) associates each socket once. Overlapped `WSARecv` and `WSASend` owe a packet even after immediate success. An immediate non-pending failure gets a synthetic failure packet. The owner checks individual status in each bounded `GetQueuedCompletionStatusEx` batch. `CancelIoEx` is reserved for final close. Control packets use a separate completion key.

The [Linux backend](../src/Rill/UringPoll.cs) submits single-shot `RECV` and `SEND` requests. By default the producer lock covers publication and enter for each request, including submissions from stolen turns. The [batched receive experiment](ring-submit.md) stages several receives on a single Balanced worker. A poll on the ring descriptor waits for completions with a deadline, and an eventfd poll wakes the owner. Cancellation acknowledgments and wakeups have reserved IDs. A successful `ASYNC_CANCEL` acknowledgment cannot retire the target's buffer.

## How much does a zero-byte IOCP receive save?

The [Windows comparison](https://github.com/davidfowl/rill/actions/runs/52283219419) ran both modes on each of two EPYC 9V45 guests, reversing the order on the second. Both used the same [build](https://github.com/davidfowl/rill/commit/35be13eff7127b45b136f78ae864852a37882579) and two workers. See the [checked report](../benchmarks/results/windows-io/summary.md) for memory, CPU, allocations and all three workloads.

With `RILL_IOCP_ZERO=1` in the benchmark host, the [Windows backend](../src/Rill/IocpPoll.cs) submits an overlapped WSARecv with one empty buffer. A successful completion schedules a nonblocking recv into the connection's normal input buffer. That recv can return bytes, EOF, would-block or an error. A notification alone never closes the stream. Cancellation and the lifetime of the operation token are unchanged.

The [page layout](../src/Rill/CompletionPoller.cs) omits the 64-byte payload on these receive slots. Writes retain their payload. The 72-byte header on Windows x64 includes OVERLAPPED, identity and transfer state. At 4,096 parked receives this removes exactly 256 KiB of slot storage. The measured managed heap after collection was 256.0 and 257.1 KiB smaller. RSS was 0.64 and 1.59 MiB lower. RSS includes runtime and resident page effects, so the full difference cannot be attributed to the buffers. Kernel memory was outside the measurement.

| One run of each mode per host | 64-byte receive | Zero-byte notification |
|---|---:|---:|
| Redis M GET/s | 1.03 / 1.21 | 1.81 / 2.04 |
| HTTP Gbit/s | 85.11 / 95.89 | 86.74 / 96.20 |
| Server CPU µs/update over 4,096 WebSockets | 7.87 / 8.46 | 10.13 / 7.51 |

One GET pipeline sends 352 bytes, so the first 64 bytes alone cannot cover the pipeline. A 22-byte masked WebSocket update can fit entirely in a staged receive. These sizes suggest why the tradeoff can differ. The Windows trials did not count recv calls or establish repeatability. The default stays at 64 bytes. The zero-byte control is internal to the experiments.

## How does RIO compare?

Rill also has an experimental [registered server and a paired client/server study](windows-rio.md). Set `UseRio = true` alone with Balanced scheduling on Windows x64. It uses a separate AcceptEx port and one registered completion queue per worker. The earlier serial probe below measures only clients.

The [client comparison](../benchmarks/Rill.Benchmarks/WindowsRioLab.cs) uses the same Rill one-worker IOCP echo server for both clients. One client posts overlapped WSASend and WSARecv. The other uses RIOSend and RIOReceive on a registered page, requests IOCP notification and dequeues the RIO result. Both serialize send and receive, validate every byte and use one socket. Each run warms 4,096 frames and measures 65,536 64-byte echoes.

RIO finished sooner in six of eight pairs. On the [first runner](../benchmarks/results/windows-io/01/echo.csv) the median was 58,355 echoes/s versus 54,573 with ordinary overlapped I/O. On the [second](../benchmarks/results/windows-io/10/echo.csv) it was 61,696 versus 60,540. Client thread CPU and p99 were mixed. The 4 KiB registration is for a single serial client. A server with many outstanding sends would need a different buffer plan. These results cannot rank server backends or estimate RIO memory at 4,096 connections.

Run the [manual Windows workflow](../.github/workflows/windows-io.yml) to repeat both experiments. For the client-only test, run `dotnet benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll rio-compare` on Windows x64. The shorter `rio` command checks correctness.

## What was checked

[Deterministic and kernel tests](../tests/Rill.Tests/CompletionTests.cs) cover partial data, operation identity, close racing successful transfer, timers, backpressure, forced GC with 133 outstanding receives, and shutdown with both directions in flight. The [bounded TLA+ model](../model/Completion.tla) checks lifetime and eventual retirement. Two negative controls release on cancel acknowledgment or accept a stale generation. Kernel liveness and correct native layouts remain separate assumptions.

The [Windows and Linux CI runs](https://github.com/davidfowl/rill/actions/runs/52277689659) also ran the independent HTTP, RESP and WebSocket clients. The following single-run checks used .NET 11 JIT, Server GC, two Balanced workers, a hierarchical wheel, and the inline timed protocols. HTTP and Redis ran for two seconds each after warm-up. WebSockets ran for three seconds at 20 ticks/s, with 128 active clients among 1,024 connected. Each server verified 7,680 updates through its clients.

| Backend | HTTP Gbit/s | Redis M GET/s | WebSocket p99 from tick | WebSocket end RSS |
|---|---:|---:|---:|---:|
| [Windows IOCP](../benchmarks/results/completions/iocp.csv) | 42.78 | 0.462 | 19.326 ms | 36.95 MiB |
| [Linux io_uring](../benchmarks/results/completions/io_uring.csv) | 44.49 | 1.528 | 3.705 ms | 52.88 MiB |

These short smoke runs were on different hosts. They include driver scheduling in tick latency, report nonzero process allocations and saw no Gen 0 collections. They do not establish a performance ranking or an allocation-free server. The [4,096-session comparison](ready-prefix.md) uses a different workload and predates these completion paths.

To repeat, build Release, set `RILL_API=inline-timed`, `RILL_TIMERS=HierarchicalWheel` and either `RILL_IOCP=1` on Windows or `RILL_RING=1` on Linux. Run `node tests/interop.mjs` and `dotnet benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll bench 1 2 3 2 all Balanced`. On Linux also set `RILL_TEST_RING=1` for the kernel tests in `dotnet run --project tests/Rill.Tests -c Release --no-build`. On Windows the test executable enables IOCP tests automatically.
