# Windows registered I/O on both endpoints

[Measured source](https://github.com/davidfowl/rill/commit/4212f97663afe2697030a178e304360e5632956e) · [Windows jobs](https://github.com/davidfowl/rill/actions/runs/52348707789) · [Runner A](../benchmarks/results/windows-rio/iocp/summary.md) · [Runner B](../benchmarks/results/windows-rio/rio/summary.md)

Keep RIO experimental. In the first measurement its strongest result was small batched echoes with the ordinary IOCP client. A [later size study](#receive-and-send-sizes) found a larger effect from the receive size. Switching both endpoints gave mixed results, and ordinary IOCP handled the application workloads more efficiently. Compare within each runner. The four-processor guests had different AMD EPYC models, a 7763 on A and a 9V74 on B. The server and driver hashes matched across hosts.

## What changed in Rill?

```csharp
using var server = new Server<MyProtocol, MyState>(new Options
{
    UseRio = true,
    Workers = 2,
    Policy = Scheduling.Balanced,
    ConnectionTimers = TimerIndex.HierarchicalWheel
});
```

Rill has an opt-in Winsock Registered I/O (RIO) transport for the existing generic server. The protocol callbacks, connection limits, turn budgets, timer semantics and output lifetime stay the same. Use Windows x64 and select a single backend. The default stays WSAPoll. The experiment rejects stealing because submission, dequeue, registration reuse and cancellation need one owner. Failure to create registered sockets or queues surfaces as an error.

```mermaid
flowchart TD
    A[AcceptEx on registered listener] -->|Dedicated acceptor IOCP| B[Admit by round robin]
    B --> F
    subgraph Home worker
        F[Runnable FIFO] --> T[Protocol turn]
        D[Due timers] --> F
        T -->|Post read or write| R[Request queue per socket]
        R --> C[Shared RIO completion queue]
        C -->|RIODequeueCompletion| P[Validate and publish completed targets]
        P --> F
        C -. One notification when armed .-> I[Worker IOCP]
        I -->|GetQueuedCompletionStatus| C
    end
    W[Admission, deadline change or stop] -->|Control key| I
```

* [Accept](../src/Rill/RioAccept.cs) uses registered listener and destination sockets with no FIONBIO. The acceptor owns one pending AcceptEx, updates the accept context and sets TCP_NODELAY and any configured keepalive. A client that resets before the accept completes, or whose socket options fail because it has already gone, is dropped and the acceptor continues. It checks for shutdown every 50 ms while waiting and drains a canceled accept. This path does not use WSAPoll.
* [Submit](../src/Rill/RioPoll.cs) creates one request queue on the first operation for each socket. At most one receive and one send per socket are in flight. The queue's socket context identifies the slot. The request token carries the slot, direction and generation. Immediate rejection owes no native completion and retires locally.
* [Wait](../src/Rill/RioQueue.cs) polls the completion queue in bounded batches. Before sleeping with targets pending, it calls RIONotify once and waits on the worker's IOCP. A control packet or timeout leaves the previous notification armed. The worker consumes its own notification before reusing the OVERLAPPED. The port packet signals the queue. A result in that queue identifies the actual operation.
* A protocol `Close` is [graceful on every backend](reliability.md#closing-with-input-unread). The worker shuts down sending and discards input until the peer closes or `LingerMs` passes. For closes that do not linger, a [finished socket](rio-close.md) still gets a send shutdown at once and closesocket 100 ms later. Before the graceful close, an immediate closesocket reset about one connection in ten thousand.
* [Cancel and retire](../src/Rill/Server.cs) closes a registered socket once, then keeps its storage until all submitted targets retire. A protocol cannot borrow a canceled handle from OnClose. Shutdown joins issuing threads, closes sockets, drains completions and only then deregisters memory. The [Windows tests](../tests/Rill.Tests/CompletionTests.cs) exercise split input, duplex timer writes, slot reuse, a stalled reader, forced GC, FIN, cancellation bursts and shutdown.

### What memory is reserved?

The worker splits a registered page into disjoint 64-byte receive ranges. A socket keeps its range from its first receive until it closes. A completed read stays in that range and the protocol copies from it. The worker posts the next receive only after the protocol has taken every byte, so a later turn can consume a partial result. The completion cells carry no read payload for RIO. The measured revision instead copied each read into a 64-byte cell and returned the range at completion. Every simultaneous send needs exclusive use of an entire registration. The worker copies output directly into a separately registered page and can send up to 4 KiB on these hosts. It recycles pages at completion and retains the high-water pool until disposal. An idle socket that has never sent anything requires no transmit registration.

Three internal options change these sizes in the [follow-up below](#receive-and-send-sizes). The defaults keep 64-byte receives, page sends and no prewarming.

Registered bytes cover only the page-aligned ranges given to Winsock. Each registration is a native aligned allocation outside the managed heaps. The measurements on this page used pinned managed arrays of up to two pages minus one byte. The [collector trace](rio-gc.md) explains the change. Account separately for the regular completion cells, session dictionary, per-socket request queues, runtime and kernel memory. Each worker sizes its completion queue for twice the global connection cap to tolerate concentration on one worker. See the [Windows API notes](native.md#windows-registered-io) for the buffer lifetime rules. This path still copies payloads.

## Isolate the client from the server

The [echo driver](../benchmarks/Rill.Benchmarks/WindowsRioBatch.cs) runs one client thread and a separate Rill process with one worker and an acceptor. Both endpoints use .NET 11, Server GC and disabled tiering on Windows loopback. The server process is fresh for each trial. The client reuses one process. Both use Winsock through native interop.

| Server | First read | Write |
|---|---|---|
| `iocp` | Posted WSARecv | Try synchronous send, post on backpressure |
| `posted` | Posted WSARecv | Always post WSASend |
| `rio` | Posted RIOReceive | Always post RIOSend |

Both clients post a receive and a send concurrently per socket. Each verifies the socket number, sequence and entire payload, handles partial progress and waits for both completions before reusing storage. IOCP takes batches with GetQueuedCompletionStatusEx. RIO uses the same queue and registration implementation as the server. The [earlier serial probe](completions.md#how-does-rio-compare) remains a separate check.

Each runner rotates all six combinations through six positions at 1, 16 and 64 sockets. Batch limit is 16, with a second 64-socket condition limited to one. A trial warms 4,096 frames and times 65,536 more. Timing starts at the client before it initiates the measured exchanges. Latency ends after both completions and validation. Each socket has one exchange in flight and the same frame quota. This closed loop includes a slow-socket tail. It cannot measure deadline misses at a fixed offered rate.

The worker is sampled on its own loop before and after the trial, after verifying both server byte totals and one pending receive per connection. The client uses the same GetThreadTimes clock locally. These CPU times exclude the acceptor, runtime helpers and other kernel threads. The clock is coarse on these machines. The CSV also contains per-thread allocation deltas, server turns, RSS, completions, batches, port calls and RIONotify calls. A port call can return immediately. The two control samples can add wakeups. The registration count is the retained pool size, independent of the number of outstanding sends at the snapshot.

### Results at 64 sockets and batch limit 16

The two runners verified 18,874,368 measured echoes across 288 trials. These rates are median thousands of echoes/s. The last two columns compare server implementations with an unchanged IOCP client.

| Runner | IOCP both | Posted server, IOCP client | RIO server, IOCP client | IOCP server, RIO client | RIO both | Higher RIO server rate | Paired worker + client CPU Δ |
|---|---:|---:|---:|---:|---:|---:|---:|
| A | 118.7 | 121.1 | 125.7 | 110.2 | 106.8 | 6/6 | −8.7% |
| B | 170.8 | 168.7 | 179.5 | 154.0 | 168.2 | 6/6 | −11.3% |

With an IOCP client, the median within-pair improvement for the RIO server was 7.2% on A and 4.8% on B. RIO also beat the post-only server in every such pair. The client choice mattered. Holding the ordinary server fixed, a RIO client improved median throughput on one socket from 21.3 to 24.2 K/s on A and 39.4 to 45.2 K/s on B. At 64 sockets and batch 16 it lost every pair to the IOCP client on both runners, for all three servers. See the reports for p99, batch-one runs and individual CPU costs.

At 4,096 idle sockets, RIO registered 256 KiB for receives. Median comparisons are inappropriate for single snapshots. Server working sets were 37.47 MiB for IOCP and 40.79 MiB for RIO on A, and 37.49 and 41.05 MiB on B.

## Application checks

The same native application clients drove both servers with two Balanced workers, inline protocols and the hierarchical wheel. The two runners reversed initial server order for these trials and for idle memory. Four pairs per runner alternated the order. Each sample used a fresh server.

* Redis uses 24 clients with pipelines of 16 GETs. Latency covers the whole pipeline. The measured window is three seconds after warm-up.
* HTTP uses eight clients verifying 1 MiB bodies over keep-alive. The measured window is three seconds after warm-up.
* WebSocket keeps 1,024 stateful sessions open. At each of 80 scheduled ticks, 128 active sessions update state. Latency starts at the intended tick and includes dispatch, TCP and verification. The offered rate is only 2,560 updates/s. Use this paced check to compare latency. It cannot establish capacity.

Each cell shows median ordinary IOCP → RIO. The eight same-host pairs per workload cover 48 trials in total.

| Runner | Redis M GET/s | HTTP Gbit/s | WebSocket scheduled p99 ms | WebSocket CPU µs/update |
|---|---:|---:|---:|---:|
| A | 0.442 → 0.143 | 48.81 → 1.67 | 19.76 → 20.25 | 19.84 → 21.36 |
| B | 0.839 → 0.283 | 70.16 → 2.86 | 17.95 → 18.56 | 10.68 → 16.02 |

The turn counts help explain the difference. A Redis pipeline carries 352 input bytes. A 64-byte RIO receive takes at least six reads to cover it. The measured RIO path used 12 turns per pipeline versus about one for IOCP. Each 1,048,660-byte HTTP reply needs 257 registered sends at 4 KiB. The records show 258 turns per response versus about five on IOCP. These limits are implementation choices. A follow-up could vary receive and transmit size separately and track the cost in retained memory.

Both servers verified every scheduled WebSocket update. RIO took two turns per update versus one on IOCP. Median measured server allocation was 104.85 B/update for RIO and 0.43 B/update for IOCP on both runners. The interval includes growth of the on-demand pools when 128 peers become active together. No application trial reported a Gen 0 collection. A prewarmed allocation test would help separate pool growth from continuing costs.

## Receive and send sizes

[Measured source](https://github.com/davidfowl/rill/commit/73b1ed8fe676c9f47257617a69bbc94e7528d27b) · [Windows jobs](https://github.com/davidfowl/rill/actions/runs/52356395496) · [Runner A](../benchmarks/results/windows-rio-sizes/iocp/summary.md) · [Runner B](../benchmarks/results/windows-rio-sizes/rio/summary.md)

**A 512-byte receive made RIO faster than ordinary IOCP on Redis in all eight rounds.** Larger send registrations recovered most of the HTTP loss but RIO still delivered about half of IOCP. Keep RIO experimental and keep the 64-byte default until memory at scale is settled.

Three internal options set the sizes. The results earlier on this page predate them.

* `RioReceiveBytes` sets the range each socket holds, a power of two from 64 through 4,096.
* `RioBulkSendBytes` adds a second pool of larger registrations, a multiple of the page size up to 1 MiB. The worker rents one only when the pending output exceeds a page and returns it at completion. Short replies keep using single pages.
* `RioWarmSends` registers that many send pages on each worker at startup and reserves the session table.

The [workflow](../.github/workflows/rio-comparison.yml) rotated ordinary IOCP and five RIO shapes through four rounds of the three application checks on each runner, reversing the order every second round. The clients, workers and windows match the [application checks](#application-checks). Each cell is a median of four fresh servers, shown as runner A / runner B. A was again an EPYC 7763 and B an EPYC 9V74. Registered KiB is the high-water total across both workers.

| Server | Redis M GET/s | Redis CPU µs/GET | Redis turns/pipeline | Redis registered KiB |
|---|---:|---:|---:|---:|
| IOCP | 0.437 / 0.728 | 3.81 / 2.16 | 1 / 1 | 0 |
| RIO, 64-byte receive | 0.152 / 0.264 | 11.91 / 6.99 | 12 / 12 | 72 / 74 |
| RIO, 512-byte receive | 0.762 / 1.302 | 2.16 / 1.25 | 2 / 2 | 80 / 80 |

With 512 bytes the within-round ratio to IOCP ranged from 1.70 to 1.96 across the eight rounds. Pipeline p99 fell from 1,289 to 764 µs on A and from 763 to 458 µs on B. A pipeline still takes two turns, one for the read and one for the posted reply.

| Server | HTTP Gbit/s | HTTP CPU µs/response | Turns/response | HTTP registered KiB |
|---|---:|---:|---:|---:|
| IOCP | 47.50 / 64.20 | 330 / 241 | 5 / 5 | 0 |
| RIO, page sends | 1.74 / 2.82 | 8,969 / 5,630 | 258 / 258 | 40 / 40 |
| RIO, 64 KiB bulk sends | 20.24 / 32.07 | 784 / 492 | 18 / 18 | 552 / 552 |

Bulk sends raised RIO goodput 9.4 to 13.6 times within a round. Against IOCP the ratio was 0.42 to 0.57, below one in all eight rounds. Each response still needs 17 registered sends and one copy per send. A larger registration or a path that sends the response memory in place is untested.

| Server | WebSocket alloc B/update | Scheduled p99 ms | Registered KiB |
|---|---:|---:|---:|
| IOCP | 0.43 / 0.43 | 19.98 / 18.18 | 0 |
| RIO, no prewarm | 104.85 / 104.85 | 20.48 / 18.33 | 576 / 576 |
| RIO, 128 warm sends per worker | 2.40 / 2.40 | 20.35 / 18.37 | 1,536 / 1,536 |

Prewarming removed 97.7% of the measured allocation, identically in all eight rounds. The remaining 2.40 B/update is still above IOCP and its source is unidentified. No trial reported a Gen 0 collection. The paced check offers only 2,560 updates/s, so it says nothing about capacity. RIO still took two turns per update.

Receive size is paid by every open socket. At 4,096 idle sockets RIO registered 256 KiB, 2 MiB and 16 MiB for 64, 512 and 4,096-byte receives. Server working sets were 41.39, 45.79 and 73.82 MiB on A and 41.38, 46.00 and 73.89 MiB on B, against 38.13 and 38.29 MiB for IOCP. These are single snapshots that include runtime startup.

The 64-byte RIO rows also changed since the first measurement, because reads now stay in the registered range. They landed close to the earlier medians. These are paired samples on shared VMs with no identical-build control, 24 clients and loopback. The Redis result needs a repeat with a blinded control and other pipeline sizes before changing a default. The Windows tests repeat every RIO lifetime check with 512-byte receives, 64 KiB bulk sends and one prewarmed send page, and with 4,096-byte receives.

## Reproduce

The [workflow](../.github/workflows/rio-comparison.yml) records the SDK, OS, processor, source commit and binary hashes alongside CSVs. Use a Windows x64 host with .NET 11, Node 24 and at least two logical processors. From a clean PowerShell session at the repository root, run the following for the two-endpoint matrix and the idle checks.

```powershell
$env:DOTNET_gcServer = '1'
$env:DOTNET_TieredCompilation = '0'
dotnet build Rill.slnx -c Release
dotnet run --project tests/Rill.Tests -c Release --no-build
$app = 'benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll'
dotnet $app rio-batch
dotnet $app rio-idle iocp
dotnet $app rio-idle rio
```

For the application runs use the alternating order and environment in the workflow. Set exactly one of `RILL_RIO=1` and `RILL_IOCP=1`. The application driver is `dotnet $app bench 1 3 4 2 all Balanced`. To rerun the offline record checks on any .NET 11 host, run these commands.

```sh
dotnet run --file scripts/RioReport.cs -- benchmarks/results/windows-rio/iocp
dotnet run --file scripts/RioReport.cs -- benchmarks/results/windows-rio/rio
dotnet run --file scripts/RioReport.cs -- benchmarks/results/windows-rio-sizes/iocp
dotnet run --file scripts/RioReport.cs -- benchmarks/results/windows-rio-sizes/rio
git diff --exit-code -- benchmarks/results/windows-rio benchmarks/results/windows-rio-sizes
```

The reports check order, row counts, frame and byte accounting, registration bounds and completion batching. Runner directory names indicate which server ran first for the idle and application measurements. Both contain all six echo combinations. These are paired samples on shared VMs with no CPU pinning or blinded identical-build control. Do not extrapolate to a physical NIC, many-core scaling or small repeatable improvements.
