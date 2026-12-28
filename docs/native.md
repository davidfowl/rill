# Rill, Tokio and a C++ epoll server

See the [WebSocket memory study](footprint.md) for the subsequent Native AOT and reply storage experiments.

For comparisons with the same compiled application code in all three servers, use the [matched trials](matched.md). The measurements below compare independent protocol implementations.

The most effective memory change in these trials was to publish the Rill host with **Native AOT**. For repeated HTTP objects the largest speedup came from changing how bytes reached the socket. For stateful updates under saturation, Tokio still sustained more requests. The scheduling policy, amount of work per wakeup and representation of output all matter.

## Five rounds with the HTTP sample

[Raw results](../benchmarks/results/deadlines/http.csv) · [HTTP parser](../samples/Rill.Http/HttpRequest.cs) · [Protocol](../samples/Rill.Http/HttpProtocol.cs)

Eight persistent connections each download a deterministic 1 MiB object repeatedly. The same client verifies the bytes for each server. Five fresh-process rounds rotate the order. The numbers are medians, with min–max throughput and total 50 ms misses. All Rill servers use two Balanced workers with the default 64 KiB base quantum. At shallow queue depths Balanced can spend up to four quanta per turn.

| Server | Gbit/s | Range | CPU µs/download | p99 ms | Downloads ≥50 ms |
|---|---:|---:|---:|---:|---:|
| Rill ordinary | 48.24 | 46.94–53.55 | 336.49 | 2.843 | 10 |
| Rill Native AOT ordinary | 49.24 | 46.18–52.48 | 337.67 | 3.189 | 4 |
| Tokio ordinary | 69.82 | 67.76–70.43 | 236.67 | 2.551 | 3 |
| C++ ordinary | 72.21 | 64.35–74.03 | 229.09 | 2.690 | 1 |
| Rill shared file | 74.02 | 56.88–77.24 | 226.11 | 1.697 | 0 |

The ordinary Rill paths remain behind. The native peers attempt large writes and parse the benchmark subset. The current Rill sample checks request framing, method, Host, length and connection tokens. The shared row reuses a Linux memfd snapshot via sendfile. Its range overlaps both native peers. There is no evidence here for a general Rill lead or for physical NIC copy avoidance. See the [earlier mixed traffic study](profiling.md) before increasing the quantum and the [design for dynamic payloads](zero-copy.md) before changing write lifetimes.

## Three workloads and the idle footprint

[Network trials](../benchmarks/results/deadlines/native/network.csv) · [Idle sweep](../benchmarks/results/deadlines/native/idle.csv) · [Paired AOT trials](../benchmarks/results/deadlines/aot/network.csv) · [Paired AOT idle sweep](../benchmarks/results/deadlines/aot/idle.csv)

These earlier sets used the original narrow HTTP parser and preceded the move into samples. Each row is a median of three trials. Use the first table for current HTTP. The Redis workload uses 24 clients, 16 GETs per pipeline and 64-byte values. The WebSocket workload schedules 2,560 updates/s across 1,024 connections. Each client checks its sequence and running total. The idle sweep opens fresh upgraded connections, waits 500 ms per step and verifies all of them again before close. No idle deadline or forced GC in these controls.

| Study | Server | HTTP Gbit/s | M GET/s | CPU µs/GET | Pipeline p99 ms | WS p99 ms | RSS 1 → 4,096 idle WS, MiB |
|---|---|---:|---:|---:|---:|---:|---:|
| Native peers | Rill | 51.16 | 3.28 | 0.553 | 0.365 | 4.249 | 37.04 → 43.17 |
| Native peers | Tokio 1.48 | 67.35 | 3.21 | 0.566 | 0.284 | 3.739 | 1.63 → 7.12 |
| Native peers | C++ epoll | 68.53 | 3.58 | 0.508 | 0.321 | 4.924 | 4.31 → 7.48 |
| Paired hosts | Rill | 45.98 | 3.15 | 0.581 | 0.419 | 5.468 | 37.08 → 43.20 |
| Paired hosts | Rill Native AOT | 47.99 | 3.06 | 0.591 | 0.484 | 6.017 | 6.05 → 7.38 |

The separate [AOT host](../benchmarks/peers/RillAot/Program.cs) compiles only the server entry point, runtime and sample protocols with invariant globalization. Both hosts verified Server GC. RSS at 4,096 clients fell 83% and the median increase from one connection fell from 6.13 to 1.32 MiB. The host, loaded libraries and compilation strategy all change together. The incremental RSS includes runtime warm-up and allocator behavior. The [managed heap and stack study](load.md) measures different quantities.

These short trials vary. The three cache throughput ranges overlap. One C++ WebSocket trial missed 176 scheduled deadlines and had 53.6 ms p99. The other two were below 5 ms and 6 ms respectively. The [saturated WebSocket workload](deadlines.md) resets a real timer per update and verifies silent peer expiry. It changes both offered load and timer behavior.

## What to borrow

The [C++ peer](../benchmarks/peers/cpp/peer.cc) uses Linux epoll and one SO_REUSEPORT listener per worker. It uses **Seastar's timer_set only** when idle deadlines are enabled. It does not run the Seastar reactor or network stack. The [Tokio peer](../benchmarks/peers/tokio/src/main.rs) runs the multithreaded runtime with two workers. Both are local benchmark implementations.

| Area | Source and mechanism | Consequence for Rill |
|---|---|---|
| Admission and locality | [Seastar POSIX stack](https://github.com/scylladb/seastar/blob/seastar-25.05.0/src/net/posix-stack.cc#L703-L743) can distribute accepts via SO_REUSEPORT. [Service groups](https://github.com/scylladb/seastar/blob/seastar-25.05.0/include/seastar/core/smp.hh#L80-L145) bound remote work. | Benchmark per-worker listeners under connection churn. Check uneven load and a global admission cap. Eliminating the acceptor saves one stack but socket hashing can create imbalance. |
| Readiness | [Seastar reactor](https://github.com/scylladb/seastar/blob/seastar-25.05.0/src/core/reactor.cc#L275-L384) speculates on readiness after successful I/O. | Rill already tries a pending send immediately. Count avoidable EAGAINs before speculative reads. An edge-triggered worker must drain to would-block or retain runnable work. See [polling](polling.md). |
| Fairness | [Seastar task quota](https://github.com/scylladb/seastar/blob/seastar-25.05.0/src/core/reactor.cc#L3816) bounds cooperative turns by time. [Tokio scheduling](https://github.com/tokio-rs/tokio/blob/tokio-1.48.0/tokio/src/runtime/mod.rs#L315-L357) combines bounded local queues, batch steals, periodic I/O checks and limited LIFO preference. | Byte budgets miss expensive callbacks. Measure elapsed time at batch boundaries under skew. Preserve connection affinity and the home queue handoff. Measure probe lateness and steals alongside bulk goodput. |
| Timers | [Seastar timer_set](https://github.com/scylladb/seastar/blob/seastar-25.05.0/include/seastar/core/timer-set.hh#L33-L230) defers sorting. [Tokio's wheel](https://github.com/tokio-rs/tokio/blob/tokio-1.48.0/tokio/src/runtime/time/wheel/mod.rs#L24-L54) has six levels of 64 slots and [separates actual from registered expiry](https://github.com/tokio-rs/tokio/blob/tokio-1.48.0/tokio/src/runtime/time/entry.rs#L31-L54). [Asio](https://github.com/chriskohlhoff/asio/blob/asio-1-32-0/asio/include/asio/detail/timer_queue.hpp#L248-L310) uses an indexed heap. | Rill now defers extensions on an optional wheel, keeps exact ordering near expiry and limits promotions. Keep measuring synchronized expiry as well as refresh. |
| Output | [Seastar temporary_buffer](https://github.com/scylladb/seastar/blob/seastar-25.05.0/include/seastar/core/temporary_buffer.hh#L40-L57) can share storage and a deleter across views. | Rill tracks one unsent range. Retain that bound. A completion-based send requires a separate release record after acceptance, including across logical close. |

## Windows Registered I/O

[WindowsRioLab](../benchmarks/Rill.Benchmarks/WindowsRioLab.cs) is a Windows x64 interoperability probe. It opens a registered Winsock client, queries the extension table, creates one request queue and an IOCP-notified completion queue, and registers one aligned page. It verifies 4,096 numbered 64-byte TCP echoes against the normal Rill WSAPoll server. Each operation checks completion identity, status and byte progress. The [Windows CI job](../.github/workflows/ci.yml) runs the probe. The [server experiment](windows-rio.md) adds an opt-in RIO backend and separately compares both endpoints.

* [RegisterBuffer](https://learn.microsoft.com/en-us/windows/win32/api/mswsock/nc-mswsock-lpfn_rioregisterbuffer) locks pages. [RIOSend](https://learn.microsoft.com/en-us/windows/win32/api/mswsock/nc-mswsock-lpfn_riosend) reserves the entire registration until completion. The probe reuses it serially. A concurrent server needs independent transmit registrations and separate [receive ranges](https://learn.microsoft.com/en-us/windows/win32/api/mswsock/nc-mswsock-lpfn_rioreceive).
* Assign each socket's [request queue](https://learn.microsoft.com/en-us/windows/win32/api/mswsock/nc-mswsock-lpfn_riocreaterequestqueue) to its owner. Size the shared completion queue for outstanding requests. [RIONotify](https://learn.microsoft.com/en-us/windows/win32/api/mswsock/nc-mswsock-lpfn_rionotify) signals the queue once. [Dequeue](https://learn.microsoft.com/en-us/windows/win32/api/mswsock/nc-mswsock-lpfn_riodequeuecompletion) in bounded batches and rearm notifications. Never let a stolen turn race the home worker's queue operations.
* Compare overlapped IOCP and RIO on the same Windows host with matched queue depth, batch size, connection count and locked memory. Idle sockets should not reserve a large transmit block each. Include teardown with in-flight operations before adopting either backend.

## Reproduce

All throughput here is application payload over Linux x64 loopback, shared four-CPU quota, two seconds of warm-up, three seconds for HTTP and Redis, six seconds for paced WebSockets. See the [host and timer setup](deadlines.md). Install .NET 10, Rust with Cargo, Git, GCC with C++20, OpenSSL development libraries, Boost and fmt headers. The native script checks out Seastar 25.05.0 at a pinned commit. Set `SEASTAR_SOURCE` for an existing checkout or `NATIVE_INCLUDE` for extra headers. The AOT publish also needs the native .NET build prerequisites, including zlib development files.

```sh
bash scripts/build-native.sh
bash scripts/compare-native.sh
NATIVE=1 bash scripts/compare-deadlines.sh
dotnet publish benchmarks/peers/RillAot -c Release -r linux-x64 -p:CppCompilerAndLinker=gcc -o artifacts/peers/aot
AOT=1 RESULTS=artifacts/aot bash scripts/compare-native.sh
HTTP_ONLY=1 ROUNDS=5 RESULTS=artifacts/http bash scripts/compare-native.sh
```

On Windows x64 use `dotnet run -c Release --project benchmarks/Rill.Benchmarks -- rio`. The ordinary library and samples need none of the optional native peers.
