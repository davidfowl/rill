# Does receive buffer preparation affect TCP throughput?

**Keep the existing receive path.** Inlining reduced the median cost of preparing space for a split frame on all three machines. In the TCP tests the candidate lost all four local Redis pairs and all four Arm64 WebSocket saturation pairs. Every machine failed the blind calibration. There is too little evidence of an application benefit to justify a larger service loop.

[Local EPYC](../benchmarks/results/input/local/summary.md) · [Hosted x64](../benchmarks/results/input/x64/summary.md) · [Arm64](../benchmarks/results/input/arm64/summary.md) · [Source](https://github.com/davidfowl/rill/commit/6672f9047d70911e0e800fbace5f37bd01b34546) · [Hosted comparisons](https://github.com/davidfowl/rill/actions/runs/52301858574)

## How much work reaches TCP?

In a [nine-run pilot](../benchmarks/results/input/pilot/pressure.csv), Rill, Tokio and C++ each verified 1,260,000 updates per trial including the drain. The client's [Linux TCP_INFO deltas](../benchmarks/results/input/pilot/tcp.csv) covered 4,092 active connections. Every trial sent 27,720,000 application bytes and received 22,680,000, one data segment in each direction per update. There were no retransmissions. The counts include neither opening the 4,096 sockets nor closing the four idle ones.

With that same segment count, scheduled p99 for Rill varied from 1.127 to 25.277 ms. In the slowest trial dispatch p99 was already 25.119 ms. The counters give no reason to change how Rill segments a reply. They cannot tell how long the kernel spent on each segment. The [earlier CPU samples](tokio-cpu.md#where-linux-spent-cpu-time) show where to look for that cost.

The pilot reused [these binaries](../benchmarks/results/input/pilot/manifest.txt) from the [recovery experiment](backlog-recovery.md). It used the fixed FIFO settings below. The comparison rebuilt every server and ran its own controls.

## What changed in the worker?

A worker usually has a spare array. When a connection needs input, [Connection.Tail](https://github.com/davidfowl/rill/blob/6672f9047d70911e0e800fbace5f37bd01b34546/src/Rill/Connections.cs) takes that spare or uses the connection's retained buffer. The candidate inlines the calculation of the writable span. Renting from the pool and making room in a full buffer stay in separate methods. Both versions use the same ownership rules and the same maximum unconsumed length.

```mermaid
flowchart TD
    B[Use retained buffer or take worker spare] --> C{At the input limit or end of the array?}
    C -- No --> F[Return writable span]
    C -- Yes --> D{Consumed prefix?}
    D -- Yes --> E[Move suffix to front]
    E --> F
    D -- No --> G{Can grow?}
    G -- Yes --> H[Rent larger buffer and copy unread bytes]
    H --> F
    G -- No --> I[Return empty span]
```

The [isolated replay](../benchmarks/peers/InputReplay.cs) visits 4,096 slots in shuffled order for 256 passes per interval. Whole makes room for 22 bytes once. Split leaves seven bytes and asks for the remaining space. Compact starts with seven bytes at the end of a full 512-byte range after a consumed prefix. It must move the suffix before the next read. The replay checks two sentinel bytes per visit, returns the spare and checks the total. It excludes TCP, parsing, timer resets and scheduling. The [tests](../tests/Rill.Tests/Tests.cs) also check the exact input limit, retained bytes after growth and compaction, and the empty span on overflow.

Native AOT median nanoseconds per visit, before → candidate. Each cell compares ten pairs of fresh processes.

| Host | Whole | Split | Compact | Service code bytes |
|---|---:|---:|---:|---:|
| [Local 9V74](../benchmarks/results/input/local/input-code.txt) | 12.72 → 10.91 | 16.35 → 11.87 | 18.79 → 15.98 | 2,193 → 2,335 |
| [Hosted 9V74](../benchmarks/results/input/x64/input-code.txt) | 10.75 → 9.61 | 14.16 → 9.98 | 16.11 → 13.79 | 2,193 → 2,335 |
| [Neoverse N2](../benchmarks/results/input/arm64/input-code.txt) | 11.19 → 9.86 | 14.18 → 10.83 | 16.87 → 14.77 | 2,128 → 2,292 |

Across JIT and Native AOT the candidate took less time in 57/60 whole, 60/60 split and 53/60 compact pairs. Local JIT compaction rose from 18.47 to 19.21 ns. All 360 timed intervals recorded zero managed bytes on the measuring thread. No run in this replay waited for I/O.

The Native AOT call sites show that the actual matched server's service method replaced the call to `Tail` with calls to `RentInput` and `MakeRoom` on their respective branches. The x64 JIT replay has two potential calls to `Tail`. Its [original listing](../benchmarks/results/input/local/baseline.asm) is 345 bytes. The [candidate listing](../benchmarks/results/input/local/candidate.asm) is 629 bytes. These listings came from separate runs with tiering off, `DOTNET_JitDisasm=Rill.InputReplay:Visit` and `DOTNET_JitDisasmDiffable=1`.

## Can the TCP runs distinguish the builds?

Each host ran eight blinded pairs of the baseline executable first. The [same limits](repeatability.md) apply across machines. A host must pass every pair and verify at least 99% of arrivals by cutoff on every run.

| Host | Pairs passing all limits | Runs meeting delivery floor |
|---|---:|---:|
| [Local 9V74](../benchmarks/results/input/local/blind/summary.md) | 0/8 | 15/16 |
| [Hosted 9V74](../benchmarks/results/input/x64/blind/summary.md) | 6/8 | 0/16 |
| [Neoverse N2](../benchmarks/results/input/arm64/blind/summary.md) | 1/8 | 3/16 |

The local guest exposed five virtual CPUs with a four-CPU quota, and the trials used four. Hosted x64 exposed four hardware threads on two cores. N2 exposed four cores. The repeatability failures have different implications. Local throughput was often stable while latency moved. On hosted x64 the server and client together consistently ran out of capacity.

Each of four workers shares one logical CPU with a sender under Linux SCHED_BATCH. Workers have private epoll instances. Rill uses speed-optimized Native AOT, Server GC, the timing wheel and `FinishReadyBatch`. All four servers use the same compiled application protocol and Nettle handshake. The two Rill hosts differ only in `Connections.cs`. Four rounds rotate trial order, with two seconds to warm up and four seconds of traffic.

| Host and implementation | HTTP Gbit/s | Redis M GET/s | Saturated WS k/s | Scheduled WS k/s | Server µs/update | Scheduled p99 ms | Idle RSS MiB |
|---|---:|---:|---:|---:|---:|---:|---:|
| Local Rill | 94.01 | 7.30 | 418.96 | 314.98 | 4.28 | 1.761 | 4.75 |
| Local candidate | 94.67 | 7.03 | 435.86 | 314.98 | 4.06 | 4.703 | 4.75 |
| Local Tokio | 99.10 | 7.75 | 388.66 | 314.98 | 4.68 | 16.062 | 8.42 |
| Local C++ epoll | 106.98 | 7.71 | 442.44 | 314.99 | 3.79 | 0.652 | 5.19 |
| Hosted 9V74 Rill | 107.91 | 3.17 | 231.67 | 231.22 | 8.09 | 1,422.950 | 6.17 |
| Hosted 9V74 candidate | 107.78 | 3.17 | 231.82 | 229.95 | 8.07 | 1,489.300 | 6.18 |
| Hosted 9V74 Tokio | 106.93 | 3.20 | 222.46 | 221.12 | 8.73 | 1,694.950 | 9.69 |
| Hosted 9V74 C++ epoll | 107.97 | 3.25 | 236.88 | 238.32 | 7.73 | 1,253.600 | 7.23 |
| N2 Rill | 99.42 | 3.13 | 267.70 | 290.11 | 5.75 | 332.550 | 5.66 |
| N2 candidate | 99.64 | 3.15 | 260.75 | 289.98 | 5.82 | 341.600 | 5.66 |
| N2 Tokio | 99.11 | 3.12 | 254.91 | 284.72 | 5.89 | 420.500 | 9.14 |
| N2 C++ epoll | 100.50 | 3.20 | 265.69 | 302.43 | 5.47 | 164.800 | 6.78 |

The WebSocket client offers 315,000 updates/s, refilling 16 positions at a time. Scheduled p99 starts at intended arrival and includes late verification through the drain. Rate counts only replies verified by second four. Server CPU covers the whole process through drain divided by all verified updates. Each column is a separate median. Saturated trials replace one credit at a time and have no arrival schedule.

**The server spends most of its CPU time in the kernel.** On N2, Rill used 0.66 µs in user mode and 5.09 µs in the kernel per scheduled update. The candidate used 0.65 and 5.16 µs. Tokio used 0.97 and 4.93 µs. C++ used 0.33 and 5.13 µs. At those system costs, even eliminating user CPU would leave all four over 4.5 µs. None of the 144 WebSocket trials recorded a retransmission.

**The load generator also waited.** Of the 353,670 late replies on local Rill at 315K/s, 320,148 were already late at dispatch. Adding 1 µs of work per update to the sender raised that fraction from 90.52% to 98.31% and median p99 from 1.761 to 38.513 ms. The FIFO can delay dispatch while earlier replies are outstanding. The observation alone cannot assign responsibility to one side. Only one of 48 ordinary trials cleared all three scheduled thresholds, using C++ epoll locally. None of 48 trials with extra client work passed. There is no evidence of spare client capacity at the target latency.

## Linux scheduling slice

A [separate local pilot](../benchmarks/results/input/slices/pressure.csv) used only the candidate, still at 315K/s. It changed the Linux fair scheduling slice under SCHED_BATCH for both processes. [Thread snapshots](../benchmarks/results/input/slices/threads.csv) during warm-up confirmed policy, affinity and slice on every worker and sender. Four pairs alternated order. A slice is a scheduling input. It does not bound the wait for a CPU.

| Observed slice | Median scheduled p99 | Late replies out of 5,040,000 | Server µs/update | Client µs/update |
|---|---:|---:|---:|---:|
| Default 2.1 ms | 10.622 ms | 449,338 | 4.06 | 6.56 |
| 100 µs | 2.374 ms | 347,452 | 4.14 | 6.96 |

All eight trials missed the latency target. Two default trials went past 18 ms. The shorter slice cost more client CPU in all four pairs. Keep OS policy unchanged. The first setup attempt could not verify thread attributes via the unavailable per-thread children file. The [pilot script](../benchmarks/results/input/slices/run.sh) finds the client’s server by parent PID instead. Run it with Bash from a build root, passing the candidate directory containing `artifacts/peers` and a fresh output directory. It requires a kernel and `chrt` supporting custom slices, plus `pgrep`.

## Memory and scope

Both Rill builds used less than 7 MiB total RSS at 4,096 idle WebSockets in every trial. The separate JIT checks on the retained implementation recorded zero measured worker allocations for the three C# samples on all three machines. Each positive control reported 4,120 bytes. The allocation checks exclude startup, native memory and work on other threads.

The matched, pinned rotation covers Rill, Tokio and C++ epoll. The [six-server measurements](ready-prefix.md) use a different placement and earlier build. Combining those rates with these would not give a contemporaneous ranking.

## Reproduce

Run the [matched transport workflow](../.github/workflows/receive.yml) with layout `input` and runner `both`. It selects Nettle for this study. For Linux x64 or Arm64 locally, use a full checkout and the [native prerequisites](native.md#reproduce) plus the Nettle development package.

```sh
MATCH_HANDSHAKE=nettle bash scripts/build-matched.sh
LAYOUT=input MATCH_HANDSHAKE=nettle bash scripts/receive-lab.sh
```

The launcher prints the output directory. [The report](../scripts/receive-report.mjs) checks the binary identities against the blind control, the order of trials, the per-sender counts, TCP byte accounting, timer expirations, memory and CPU. The separately instrumented allocation checks exercise the C# samples on the JIT. Production Native AOT servers have those probes disabled.
