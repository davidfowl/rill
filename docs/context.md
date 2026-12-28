# Should connection checks be forced inline?

**Keep the existing implementation.** The inlining candidate won every isolated JIT pair on both machines. Under saturated WebSocket traffic on x64, it lost all four throughput pairs and used more server CPU in all four. The Arm64 TCP results show little difference. The [candidate](https://github.com/davidfowl/rill/commit/c0c42c3b8a8534d24a86bcf551d52c1670ac9c97) is available for repeat runs.

[Hosted jobs](https://github.com/davidfowl/rill/actions/runs/52203239661) · [EPYC TCP](../benchmarks/results/context/x64/summary.md) · [Neoverse TCP](../benchmarks/results/context/arm64/summary.md) · [Per-sender measurements](reserve.md)

## What changed in generated code?

The [original connection context](https://github.com/davidfowl/rill/blob/3d91530ce7425f2553b14d31059fb55797866d8a/src/Rill/IProtocol.cs) validates the consumed byte count, converts a relative timeout to clock ticks and checks the borrowed output range. The experiment requested inlining at those three sites, moved exception construction to helpers and kept the general 128-bit clock conversion out of line. Both versions reject invalid ranges, preserve checked arithmetic and round fractional ticks upward.

In the matched TCP host, three direct calls disappeared from the ordinary path of `MatchedProtocol.OnRead`. Native AOT expanded the method from 827 to 949 bytes on [x64](../benchmarks/results/context/x64/calls.txt) and 808 to 924 on [Arm64](../benchmarks/results/context/arm64/calls.txt). Each listing resolves direct calls against the debug symbols of that particular server. These are static observations. The measurements cannot attribute performance differences to instruction cache behavior.

## C# callback cost

The [probe](../benchmarks/peers/ContextProbe.cs) upgrades 4,096 slots through the C# sample, warms up for 64 passes and measures 512 more. Each of 2,097,152 calls parses a masked binary frame, advances a signed counter, consumes input, resets a three-second deadline, submits the output range and runs write completion. The driver checks the sequence and sum before releasing the range. It uses deterministic masks and excludes sockets, polling and timer delivery. The JIT runs without tiering. Native AOT favors speed. Each process uses Server GC.

| Machine | Compiler | Before ns/update | Inline ns/update | Faster pairs | Managed bytes |
|---|---|---:|---:|---:|---:|
| [EPYC 9V45](../benchmarks/results/context/x64/context.md) | JIT | 38.96 | 37.11 | 10/10 | 0 |
| EPYC 9V45 | Native AOT | 34.81 | 33.10 | 10/10 | 0 |
| [Neoverse V3](../benchmarks/results/context/arm64/context.md) | JIT | 65.00 | 62.28 | 10/10 | 0 |
| Neoverse V3 | Native AOT | 53.43 | 54.65 | 4/10 | 0 |

Each pair alternates execution order. The allocation counter covers the current thread during the measured callback loop. The [separate network allocation probe](footprint.md#native-aot-at-the-transport-connection-counts) covers the full worker path.

## What happened over TCP?

Four rounds on each machine rotated two Rill builds, Tokio and C++ epoll. Each had one listener, four pinned workers and the same compiled wire protocol, with Nettle for the upgrade. Each worker shared its logical CPU with its client sender under Linux SCHED_BATCH. Rill used speed-optimized Native AOT, Server GC, ready batch completion, reply reuse and the hierarchical wheel. The Rill sources differed only in `IProtocol.cs`. Each process started fresh. Active tests ran for four seconds after two seconds of warm-up. Idle RSS counts shared mappings and excludes clients and kernel socket buffers.

| Machine and build | HTTP Gbit/s | Redis M GET/s | Saturated WS k/s | Server µs/update | Send p99 µs | Idle RSS MiB |
|---|---:|---:|---:|---:|---:|---:|
| EPYC before | 140.53 | 3.77 | 274.78 | 6.74 | 275 | 6.16 |
| EPYC inline | 140.41 | 3.81 | 260.07 | 6.91 | 366 | 6.00 |
| V3 before | 138.00 | 9.01 | 662.70 | 2.88 | 104 | 5.48 |
| V3 inline | 138.27 | 9.03 | 661.73 | 2.88 | 104 | 5.48 |

The EPYC exposes two physical cores with SMT. Inlining reduced saturated WebSocket throughput by 0.8–7.7% within pairs. Under a scheduled offer of 315K/s it improved throughput and scheduled p99 in three rounds. Even then its median scheduled p99 was 672 ms. The median Redis throughput improved slightly but remained below 4M GETs/s. These results do not justify forcing larger callbacks on every application.

### Baseline on Neoverse V3

The following medians come from the same V3 rotation. All servers verified a 1 MiB HTTP body over ordinary writes and pipelines of 16 Redis GETs. WebSocket saturation uses a 16-position FIFO and single refills. Scheduled trials use pooled groups of 16, a paced primer and the original arrival clock. They require four silent sessions to expire, every active session to progress and all replies through the drain to verify.

| Server | HTTP Gbit/s | Redis M GET/s | Saturated WS k/s | Scheduled verified k/s | Scheduled server µs/update | Scheduled p99 µs | Idle RSS MiB |
|---|---:|---:|---:|---:|---:|---:|---:|
| Rill | 138.00 | 9.01 | 662.70 | 314.99 | 2.87 | 138 | 5.48 |
| Tokio | 138.73 | 9.06 | 649.60 | 314.99 | 2.95 | 140 | 9.14 |
| C++ epoll | 138.56 | 9.22 | 687.45 | 314.99 | 2.64 | 134 | 6.78 |

Rill exceeded all three throughput thresholds here and stayed within the CPU, latency and RSS budgets. C++ delivered more WebSocket and Redis throughput. Tokio led on HTTP. Rill had the lowest idle RSS at 4,096 WebSockets. The shared CPU layout and capped arrival rate limit what the test can establish about independent client capacity.

## Repeat the comparison

Use a full clone with the [matched build dependencies](native.md) on Linux x64 or Arm64. The [driver](../scripts/receive-lab.sh) pins both source revisions and compiles the [callback probe](../scripts/compare-context.sh) separately. The manual matched transport workflow also accepts the `context` layout and `nettle` handshake.

```sh
MATCH_HANDSHAKE=nettle bash scripts/build-matched.sh
LAYOUT=context bash scripts/receive-lab.sh
```
