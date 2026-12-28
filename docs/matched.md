# Does the WebSocket scheduler need to change?

The [current comparison](comparison.md) measures all three workloads on two Linux hosts. The [arrival study](rates.md) separates the client's dispatch delay from time spent waiting for a verified response.

The [six-transport follow-up](receive.md) uses the same compiled parser with libuv, Netty and Kestrel as well. Its runner and CPU topology differ from this three-server study.

**Keep Balanced and the existing round-robin acceptor as the defaults.** The current WebSocket result depends on how quickly the client can issue work, what each wake costs and how long the client waits to read replies. A worker consuming less than one core can be waiting for incoming data. Extra work stealing cannot by itself fix that.

[Full comparison](../benchmarks/results/matched/summary.md) · [Scheduling controls](../benchmarks/results/matched/policies/summary.md) · [Raw data](../benchmarks/results/matched)

The [kernel investigation](kernel.md) follows up on duplicate readiness, process CPU, syscall costs and the load generator.

## Which change is worth testing?

The [policy matrix](../benchmarks/results/matched/policies/summary.md) repeats the same two-sender rolling workload with different settings on the existing worker loop. Linux x64, 4,096 stateful WebSockets, one idle deadline per socket, three fresh runs for each row. Each sender has a window of 32 updates across its own connections.

| Server and configuration | k updates/s (range) | p99 µs | Server µs/update | Client µs/update |
|---|---:|---:|---:|---:|
| Rill Balanced, level | 231 (209–235) | 798 | 5.91 | 8.35 |
| Rill Balanced, edge | 252 (237–284) | 420 | 5.93 | 7.80 |
| Rill Balanced, one-shot | 238 (235–260) | 715 | 6.14 | 8.01 |
| Rill Steal | 275 (272–285) | 547 | 6.53 | 7.00 |
| Rill Balanced, level and wheel | 222 (169–246) | 856 | 5.84 | 8.66 |
| Tokio | 293 (274–303) | 418 | 5.90 | 6.71 |
| C++ epoll | 233 (162–244) | 573 | 5.07 | 8.38 |

**Edge-triggered epoll is the first candidate for further testing.** It had the lowest Rill p99 and similar server CPU cost to level triggering here. Balanced with level triggering returns to the scheduler after sending the reply. Edge triggering reads again until would-block or a fairness limit. It paid for one extra would-block per update. The client spent less time in the kernel, 6.91 vs 7.43 µs/update. The two sides interact through the same kernel. Validate under skew, slow receivers and independent client hardware before changing a default.

**Steal moved 15 of 3,329,195 turns** over three runs. Steal also drains reads, uses one-shot readiness, adapts the polling interval and changes timer synchronization. Attributing its throughput gain to moving work would misread the counters. The level-triggered run spent 4.50 µs/update in the kernel alone, already around the entire 4.5 µs server CPU target. Reducing managed dispatch costs alone has limited upside on this host.

The [follow-up control](../benchmarks/results/matched/adaptive/summary.md) compared Balanced, Adaptive and Steal in a fresh rotation. Adaptive and Steal both adjust the polling interval and byte budget, drain reads to would-block and rearm one-shot interest. Steal additionally synchronizes cross-worker access, checks other queues and shortens the idle wait cap from 25 ms to 2 ms.

| Policy | k updates/s (range) | p99 µs | Server µs/update |
|---|---:|---:|---:|
| Balanced | 232 (198–245) | 715 | 5.96 |
| Adaptive | 245 (227–280) | 914 | 6.47 |
| Steal | 249 (248–269) | 790 | 6.79 |

The Adaptive and Steal ranges overlap. Steal used more CPU per update and neither beat Balanced on p99 in this rotation. Test stealing with skewed service times or hot connections before using it for an evenly distributed workload.

## How much does the generator matter?

### Two workers, two senders and 64 outstanding slots

Three fresh processes per server, shuffled connections, one replacement per verified reply. Values are medians. Throughput and latency cover the entire pair. CPU is split by process.

| Server | k updates/s (range) | p99 µs | Server µs/update | Client µs/update | Server cores | Client cores |
|---|---:|---:|---:|---:|---:|---:|
| Rill | 242 (223–261) | 525 | 5.77 | 8.06 | 1.36 | 1.95 |
| Tokio | 263 (261–283) | 717 | 6.30 | 7.26 | 1.66 | 1.91 |
| C++ epoll | 241 (217–246) | 493 | 5.26 | 8.15 | 1.29 | 1.98 |

Rill used less server CPU per verified update than Tokio in this test. Its client consumed more. Rill's two sender threads used nearly two cores. Increasing the sender count from two to four moved Rill to 248K/s but doubled p99 to 1,056 µs. Eight senders fell to 213K/s. The result depends on the runtime. C++ reached 303K/s with four senders at 1,243 µs p99.

With the previous batch shape of 64 sends followed by 64 reads per lane, shuffling connections moved Rill from 231K to 233K/s. Rill recorded 204 voluntary server switches per thousand updates in linear order and 150 shuffled. Tokio recorded 65 and 81 respectively. These switches are a reason to measure the poll-to-sleep transition. They do not establish that the worker queues were imbalanced.

### The 300K/s target

The [paced follow-up](pacing.md) counts how many updates actually started and finished inside the four-second schedule. It also measures time that the FIFO reader adds by waiting for future sends.

Each lane retains its original sequence of scheduled times even when late. Every run completed all 1.2 million scheduled updates. Actual elapsed time includes catch-up.

| Server | Verified k/s | Send to verification p99 | Scheduled to verification p99 |
|---|---:|---:|---:|
| Rill | 176 | 1,300 µs | 2.796 s |
| Tokio | 252 | 452 µs | 0.732 s |
| C++ epoll | 218 | 428 µs | 1.453 s |

All three fell behind the schedule. Even at 150K/s, Rill's median 358 µs p99 measured from submission became 21.4 ms measured from the scheduled time. **Generator headroom at the target remains unproven.** These results describe this loopback deployment. A capacity claim needs independent client CPU capacity, negligible dispatch lag and stable throughput as client capacity increases. Keep the same application, hardware allocation and offered-load schedule across all servers.

[Earlier diagnostic runs](../benchmarks/results/matched/exploratory/README.md) include CPU placement and an unsuccessful experiment with extra nonblocking polls.

## The other workloads

| Server | HTTP Gbit/s | CPU µs/object | Redis M GET/s | CPU µs/GET | Idle RSS at 4,096 WebSockets |
|---|---:|---:|---:|---:|---:|
| Rill, JIT and Server GC | 61.41 | 263.58 | 3.31 | 0.541 | 36.41 MiB |
| Tokio | 55.73 | 290.37 | 2.32 | 0.734 | 10.14 MiB |
| C++ epoll | 64.20 | 254.75 | 2.63 | 0.634 | 7.57 MiB |

[HTTP and Redis](../benchmarks/results/matched/network.csv) used eight and 24 clients respectively. Each ran for three seconds after two seconds of warm-up. The [idle sweep](../benchmarks/results/matched/idle.csv) sampled after 500 ms at each connection count without a deadline or forced collection, then verified every session again. These runs use ordinary writes. Native AOT, sendfile and the sample parsers have separate measurements in the [earlier study](native.md). These short runs do not establish a general lead.

## What the comparison holds constant

The [C# adapter](../benchmarks/Rill.Benchmarks/MatchedProtocol.cs), [Rust adapter](../benchmarks/peers/tokio/src/matched.rs) and [C++ adapter](../benchmarks/peers/cpp/peer.cc) all call the **same compiled function** in [wire.c](../benchmarks/peers/matched/wire.c). Each run starts a fresh server and uses the same external .NET client. The [manifest](../benchmarks/results/matched/manifest.txt) records hashes of the library and both data fixtures. The library is a Linux benchmark dependency only. Keep these restricted protocols on trusted loopback.

```mermaid
flowchart LR
  C[Common load generator] -->|TCP| R[Rill workers]
  C -->|TCP| T[Tokio tasks]
  C -->|TCP| E[C++ epoll workers]
  R --> W
  T --> W
  E --> W
  W[wire_step] --> D[Consumed bytes, reply range, timer and close flags]
  D --> A[Owning runtime performs writes and schedules expiry]
```

| Workload | Application contract shared by every server |
|---|---|
| HTTP | Match the same GET and return the same 1 MiB object and headers. Attempt the complete response using ordinary writes. Rill uses a 2 MiB base quantum for this control. The sample default remains 64 KiB. |
| Redis | Validate exactly 16 RESP GET commands per batch, including across partial reads. Copy 16 indexed 64-byte values plus RESP framing into a 1,136-byte reply. |
| WebSocket | Complete the upgrade, unmask a 22-byte frame, check the sequence, add a signed delta with overflow checking and emit an 18-byte reply. Arm the idle deadline after upgrade and replace it only after a complete valid update. Flush the empty close acknowledgement. |

Each connection uses a 32-byte wire state, up to 512 bytes of pending input, and a 160-byte response area for HTTP or WebSockets. All peers set TCP_NODELAY, retain unsent output and resume parsing after it drains. The [independent test](../tests/matched.mjs) exercises segmentation, pipelining, invalid messages and expiry.

What still varies is important. Rill assigns accepted connections round-robin to workers, borrows pooled input and crosses a P/Invoke boundary. Tokio schedules a task per socket and owns the timer driver. C++ uses one SO_REUSEPORT listener per worker with Seastar's timer_set. Rust and C++ keep per-connection receive storage. The language boundary, socket calls, allocations, admission, buffering, thread placement, poller and timer costs all remain in the result. A difference between servers cannot by itself identify a scheduler change. The [earlier comparisons](native.md) also varied the parsers.

## How the load generator is checked

[RefreshLab](../benchmarks/Rill.Benchmarks/RefreshLab.cs) upgrades 4,096 connections and checks an initial update on every socket. During the four-second measurement, four peers go silent and must reach EOF after their three-second deadlines. The other 4,092 must each make progress. A sender owns a disjoint share of connections and allows at most one unverified update per connection. It verifies every response, including the outstanding tail, then checks every surviving session again before close. On the managed Rill peers the client also cross-checks exact transport byte counts, live connections, faults and rejections.

Each run uses two seconds of warm-up, two server workers and a fresh mask per frame from a buffer filled by the cryptographic RNG. Each study rotates server and configuration order across three rounds. No run is discarded for being slow.

| Study | What changes | What to look for |
|---|---|---|
| [Order](../benchmarks/results/matched/order.csv) | Two senders each send 64 then read 64, in connection order or a fixed permutation | Does an ordered client interact with round-robin admission? |
| [Senders](../benchmarks/results/matched/senders.csv) | One, two, four or eight senders share 64 slots and refill one slot after each verification | More senders change CPU contention and head-of-line blocking even at the same aggregate window. |
| [Offered load](../benchmarks/results/matched/pace.csv) | Two senders, 16 slots each, one refill, absolute target times at 150K, 200K and 300K updates/s | Measure time waiting to dispatch as well as time until verification. Finish all scheduled work even if it takes longer than four seconds. |
| [Policies](../benchmarks/results/matched/policies/policies.csv) | Two senders, 32 slots each, one refill, shuffled order, same protocol and worker count | Compare Rill with a different poll mode, timer index or stealing policy. Count would-block returns, rearms, polls and steals. |

Latency ends when the client verifies the reply. A full rolling window imposes a delay even if the server responded sooner. In the paced study the nominal wait for 15 following sends on the same lane is roughly 200 µs at 150K/s. A bounded window and in-order verification can propagate a slow reply to later dispatches. Dispatch lag measures the failure of the **pair** to deliver the schedule. It includes client CPU pressure and server backpressure. Pacing spins until the target time, so client CPU there includes waiting. The scheduled p99 is computed per update from its due time, never by adding two percentiles.

The client and server shared a Linux x64 machine with five visible CPUs and a four-CPU quota. CPU cores are process CPU seconds divided by measured wall seconds. Cgroup throttling is a host constraint shared with other activity. Context switch deltas count threads visible at both endpoints. A voluntary switch can have many causes. The first matrix sampled the client after joining its senders, so the two incomplete client switch columns were dropped. The policy run holds generators alive for sampling, excludes histogram merging from elapsed time, and adds user and kernel CPU accounting. Compare within each matrix. Allocation counters include the managed control channel. Empty fields indicate unavailable measurements.

## Reproduce

Install the [native build dependencies](native.md#reproduce), Node.js 24 and Linux taskset. Allow at least 4,200 open files per process. The ordinary Rill build needs none of the optional native benchmark dependencies.

```sh
bash scripts/build-matched.sh
node tests/matched.mjs
bash scripts/compare-matched.sh
node scripts/matched-report.mjs artifacts/matched

RESULTS=artifacts/policies STUDIES=policies \
  PEERS="match-rill match-edge match-oneshot match-steal match-wheel match-tokio match-cpp" \
  bash scripts/compare-matched.sh
node scripts/matched-report.mjs artifacts/policies

RESULTS=artifacts/adaptive STUDIES=policies \
  PEERS="match-rill match-adaptive match-steal" bash scripts/compare-matched.sh
node scripts/matched-report.mjs artifacts/adaptive
```

Use the output directory printed by the script if a previous study already exists. Set `ROUNDS` to increase repetitions. The [report generator](../scripts/matched-report.mjs) checks for missing or duplicate runs, wrong workloads and missing updates before writing medians. For the optional Native AOT adapter, publish the [AOT host](native.md#reproduce), run `node tests/matched.mjs --aot` and include `match-aot` in `PEERS`.

For individual tests, the positional arguments after `pressure` are engine, connections, seconds, warm-up, run, workers, senders, window per sender, replies before refill, mask generation and optional total updates per second. Use `single` for one RNG call per frame. Omit the rate for saturation. To isolate CPU placement on a suitable host, set `RILL_SERVER_CPUS` and use taskset to restrict the parent. Keep the same masks across peers and record the topology. Server GC requires at least two CPUs visible to the managed server.

```sh
app=benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll
dotnet "$app" pressure header
RILL_WS_ORDER=shuffle dotnet "$app" pressure match-rill 4096 4 2 1 2 2 16 1 buffer 200000
```
