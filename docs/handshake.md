# How much idle memory belongs to the WebSocket handshake?

Rill used a median **5.97 MiB RSS** with Nettle and **10.23 MiB** with OpenSSL at 4,096 idle WebSockets. The server binary stayed the same. Changing the dependency used by the common application saved 4.26 MiB of RSS in the median pair, including 3.87 MiB in resident library mappings. The private-memory difference was 0.59 MiB.

[Six-server comparison](../benchmarks/results/handshake/x64/summary.md) · [144 snapshots](../benchmarks/results/handshake/x64/idle.csv) · [Runner and binary hashes](../benchmarks/results/handshake/x64/manifest.txt) · [Workflow run](https://github.com/davidfowl/rill/actions/runs/52166386810)

## What changed?

The [matched protocol](../benchmarks/peers/matched/wire.c) computes the RFC 6455 accept value once per connection. Both variants validate a canonical Base64 client key and hash the original ASCII key plus the protocol GUID. OpenSSL supplies SHA-1 and Base64 by default. The alternative build uses Nettle for both operations. This is the WebSocket upgrade on plaintext loopback. Neither variant implements TLS.

One Linux x64 runner with four logical CPUs on two cores ran all 48 processes. Each of the six server binaries loaded each variant four times. The [driver](../scripts/compare-handshake.sh) alternates which provider goes first and rotates server order. Rill uses speed-optimized Native AOT, Server GC, four workers, a timing wheel, ready batch completion, worker-local reply reuse and the diagnostic counters. Every transport passes the same [protocol checks](../tests/matched.mjs) with each provider, including a known accept value, random keys and malformed keys.

Each process accumulates 1, 1,024 and 4,096 upgraded clients. Each new connection sends an update, verifies the reply and has a five-minute idle timeout. At each population the client waits 500 ms before collecting server memory. After the last sample every client must verify another update and close cleanly. This tests live idle state shortly after admission. The driver does not wait five minutes to observe timeout expiry.

## How to read the numbers

- RSS counts all resident pages in the server process, including shared library pages. The goal is below 7 MiB including the upgrade. Rill met it in four of four Nettle trials and zero OpenSSL trials.
- PSS apportions shared pages among processes. Private memory counts clean and dirty pages private to this process. With Nettle the C++ peer had slightly lower private memory than Rill, 3.65 versus 3.80 MiB. Rill had lower total RSS, 5.97 versus 7.24 MiB.
- The [mapping count](../benchmarks/Rill.Benchmarks/ResidentMemory.cs) sums RSS for libcrypto, libssl and libnettle in Linux smaps. It overlaps the other totals. Kernel socket memory and the client process are outside these totals.
- At one connection the median RSS difference was already 4.26 MiB. Attributing that saving to smaller per-session objects would misrepresent the change. A process that already uses OpenSSL elsewhere can have a different result.

Neither the Rill library nor the C# WebSocket sample depends on Nettle. This experiment changes only the shared benchmark application.

## Reproduce

Install the [matched build prerequisites](../benchmarks/peers/README.md) plus `nettle-dev` on Ubuntu. Use a clean checkout with four allowed logical CPUs and enough file descriptors for both processes. The manual **WebSocket handshake memory** workflow automates the same commands.

```sh
MATCH_SHARED=1 bash scripts/build-matched.sh
bash scripts/compare-handshake.sh
node scripts/handshake-report.mjs benchmarks/results/handshake/x64
```
