# Can the client deliver 300,000 WebSocket updates per second?

**No pairing sustained the offered rate across the three runs.** On this shared host Rill and three sender threads verified a median 245.9K updates/s inside the target window. Every 300K/s trial finished that window with exactly 72 requests in flight. The much larger backlog had yet to start.

An arrival schedule assigns each request a time to start. Counting all completed requests after a slow run hides how many actually arrived in the target interval. A second problem is that the generator decides when to read a reply. A latency measurement can include time the client spent waiting to send a later update.

[Results](../benchmarks/results/pacing/summary.md) · [Every run](../benchmarks/results/pacing/pressure.csv) · [Harness](../benchmarks/Rill.Benchmarks/RefreshLab.cs) · [Shared application](matched.md) · [Kernel costs](kernel.md)

The [arrival scheduling experiment](arrivals.md) compares fixed partitions and pooled groups with disjoint CPU sets. It also raises the offered rate to 360K/s to test client headroom.

The [sender follow-up](senders.md) compares spinning and sleeping on the same arrival schedule and traces consecutive late starts. A [single-process study](single-process.md) measures the two intervals on each late update and compares fixed and pooled arrival schedules. The [CPU placement follow-up](locality.md) gives each sender a dedicated single-worker endpoint. It separates the effect of sharing a CPU from each runtime’s connection distribution.

## What was outstanding at four seconds?

The original FIFO reader ran the same 1.2 million scheduled updates with each server. The rates in the table count only verified replies within four seconds. The CPU and dispatch-to-verification p99 columns cover all updates including catch-up. Each entry is the median of three runs.

| Server | Two senders, k/s | Three senders, k/s | Three-sender range, k/s | Server CPU µs/update with three | p99 µs with three |
|---|---:|---:|---:|---:|---:|
| Rill | 207.8 | 245.9 | 146.5–247.3 | 6.53 | 1,383 |
| Tokio | 234.6 | 223.8 | 148.9–268.2 | 7.78 | 1,727 |
| C++ epoll | 196.5 | 268.2 | 245.4–283.1 | 5.92 | 1,646 |

For example, in Rill’s third three-sender run **983,445 replies were verified, 72 were outstanding and 216,483 updates had yet to start** at the deadline. This includes delays caused by the bounded window. A full window prevents a sender from dispatching new work until it verifies an older reply. Delayed dispatch alone cannot identify which side limited the pair.

Round two slowed sharply across servers, including a 100K/s Rill control. All runs are included. The ranges overlap, the third sender changes the results and the cgroup sometimes throttles the processes. An independent measurement of generator headroom still requires spare CPU and negligible dispatch delay at the target.

## Three timestamps for one request

```mermaid
flowchart LR
    T[Scheduled arrival] -->|Dispatch delay| S[Client starts update]
    S -->|Encode, send, service, read, check| V[Reply verified]
    T -. Scheduled latency .-> V
```

The [generator](../benchmarks/Rill.Benchmarks/RefreshLab.cs) gives each sender a disjoint set of shuffled sockets. Sender number *i* starts at arrival *i* and adds the number of senders to its ordinal after each actual update. The scheduled timestamp is the original start plus the ordinal divided by the aggregate rate. The clock keeps advancing when a sender falls behind. Every run checks all replies and all four idle expirations.

* **Dispatch** is timestamped before masking and sending. It records when work starts in the generator. The kernel may accept bytes later.
* **Verification** requires the correct per-connection sequence and signed total. Send-to-verification latency includes the server, network stack and client read policy.
* **Scheduled latency** covers both intervals. A request already 500 µs late at dispatch cannot meet a 500 µs end-to-end budget. The two miss counts overlap.

At 300K/s the four-second interval contains 1.2 million scheduled updates. `dispatch_by_end` and `verified_by_end` count starts and completions strictly before its end. Their difference is bounded by the number of outstanding slots. The rest of the undispatched work is still owed. The client catches up and drains pending replies, so `updates_s` includes that extra elapsed time. The report also divides `verified_by_end` by exactly four seconds. CPU includes the drain and the sender’s deliberate spin between scheduled arrivals.

## How the reader can add 700 µs

With two senders at a combined 100K/s, each sender starts a request every 20 µs. The original FIFO client fills 36 slots before reading the oldest reply. On schedule, that takes 35 × 20 µs, or **700 µs**. A reply could already be available while the sender is waiting for the next scheduled send.

The Linux `eager` control uses time before the next scheduled send to check the oldest outstanding reply with `recv(MSG_DONTWAIT)`. An empty read leaves that reply pending and the sender waits for the original target time. A successful read checks the full reply before advancing. A partial read finishes on the normal blocking path. A full window still enforces backpressure. Both modes preserve request order and the maximum window. Eager reading can reduce the actual number of outstanding requests and change the server’s arrival pattern.

At 100K/s the [three paired trials](../benchmarks/results/pacing/pressure.csv) put median dispatch-to-verification latency at **709 µs with the fixed window and 33 µs with eager reads**. The median fraction of updates that took at least 500 µs from their scheduled arrival fell from 99.99% to 9.11%. Median scheduled p99 was still 11.069 ms with eager reads. The reader changes when the client observes replies. These figures cannot establish when the server finished each write.

At 300K/s, **none of the three eager runs made a single early read attempt**. The client was already behind schedule. The different rates of the two reader configurations at that load cannot be attributed to successful early reads. Keep the fixed reader for historical comparisons and check the eager control for paced latency at lighter loads. Neither the server scheduler nor the default client mode changed.

## Test design

The [pilots](../benchmarks/results/pacing/pilots/README.md) used one run per configuration. The main study used three fresh processes per setting, two seconds of warm-up, ordinary Release builds and no syscall timing probes. Rill used the JIT, Server GC, Balanced scheduling and a heap of bound deadlines. The two-worker Linux servers all called the same compiled application. The 4,096 sockets had three-second deadlines. Every 1,024th connection stopped sending after warm-up, leaving 4,092 active sessions. The client verified EOF on all four and rechecked each surviving session after the timed interval.

The server order rotates on each round. Two senders have 36 slots each, three senders have 24. Adding a sender changes per-sender depth, CPU placement and contention within the quota. This is a sensitivity test. It cannot isolate independent server capacity.

## Reproduce on Linux

Use the [matched build prerequisites](native.md#reproduce) and allow over 4,096 file descriptors per process. Select disjoint client and server CPU lists for the machine. The recorded VM has five visible logical CPUs and a shared quota of four CPUs. The third sender gains access to one extra logical CPU while sharing the same quota.

```sh
bash scripts/build-matched.sh
node tests/pacing.mjs
RILL_SERVER_CPUS=1,3 TWO_CPUS=0,2 THREE_CPUS=0,2,4 bash scripts/compare-pacing.sh
node scripts/pacing-report.mjs artifacts/pacing
```

For a single trial after the build, run the following command from the repository root. Omit the final `eager` argument for the original reader. Eager mode requires Linux, a positive rate, FIFO completions and no read retries.

```sh
app=benchmarks/Rill.Benchmarks/bin/Release/net10.0/Rill.Benchmarks.dll
RILL_WS_ORDER=shuffle dotnet "$app" pressure match-rill 4096 4 2 1 2 2 36 1 buffer 100000 eager
```
