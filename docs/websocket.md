# WebSocket on Rill

The [sample](../samples/Rill.WebSockets/Program.cs) puts two workloads behind the same `IProtocol<RealtimeState>`. The counter needs predictable work per update. The echo server needs to handle messages larger than the receive buffer and control frames arriving between fragments. Both use Rill's native transport, borrowed buffers and connection timers. No changes to the public runtime API were needed.

```sh
dotnet run --project samples/Rill.WebSockets -c Release -- 8081 Balanced 2
```

* Connect to `ws://127.0.0.1:8081/state` for [ordered counter updates](../samples/README.md#stateful-websocket). Each binary message contains two signed big-endian 64-bit integers. Send a sequence starting at one and a delta. Receive the sequence and the new total. Only a complete, valid message advances the counter.
* Connect to `ws://127.0.0.1:8081/echo` or `/` for text and binary echo, including empty messages. The reply preserves the message and its type. The server may choose different fragment boundaries.

The [counter burst study](counter-bursts.md) measures the C# implementation when several updates arrive together. The server can send up to seven independent response frames from its existing buffer. It never waits for another message to fill a batch.

## What the low-level API has to do

```mermaid
stateDiagram-v2
    [*] --> Upgrade
    Upgrade --> Upgrade: Incomplete HTTP request
    Upgrade --> Frame: Write 101 and drain
    Frame --> Frame: Partial header or control frame handled
    Frame --> Counter: Binary update on /state
    Frame --> Echo: Data frame on /echo
    Counter --> Frame: Retain fragment or write total
    Echo --> Echo: Consume a piece and drain output
    Echo --> Frame: Frame complete
    Frame --> Closing: Close or protocol error
    Closing --> [*]: Output drained
```

[WebSocketProtocol.cs](../samples/Rill.WebSockets/WebSocketProtocol.cs) owns consumption, write lifetime and deadlines. Its eight-byte result carries the consumed byte count, reply length and close flag. The pending buffer stays in the connection state.

1. `OnRead` receives a span valid for the callback. For a partial header it consumes nothing. Rill keeps the prefix and supplies it with the next read. An upgrade followed immediately by a frame consumes exactly the HTTP header.
2. Once a frame header is complete, echo can stream the payload. The parser carries the remaining byte count, four-byte mask position, message type and partial UTF-8 scalar across reads. A continuation frame gets a fresh mask. A ping between fragments gets a pong without disturbing message state.
3. `c.Consume(n)` advances input. `c.Write(state.Buffer, 0, length)` lends one array range to Rill. The protocol must keep it intact until `OnWritable` or `OnClose`, including during short writes. This bounds pending echo output to one 16 KiB range per connection. Backpressure delays the next piece. Earlier fragments can already be on the wire when a later fragment fails validation.
4. `OnWritable` makes the storage reusable. Small replies use a 129-byte buffer with one spare per worker. Larger buffers return to `ArrayPool<byte>`. `OnClose` also disposes the inflater. The sample refreshes its five-minute deadline on parser progress. The hierarchical timing wheel calls `OnTimer` on expiry and the sample aborts the connection.

The common counter path recognizes the complete 22-byte masked frame, XORs the two words with the repeated mask and writes an 18-byte response. A fragmented update needs a 16-byte scratch array allocated on first use. The echo stream and the counter’s optional scratch array share one reference slot because the route is fixed. Ordinary counter connections never construct an echo parser or inflater.

Each compressed connection owns its inflater and history. The synchronous decoder borrows a thread-local input buffer for one call. After a worker change the next call uses the new worker's buffer. The [cost study](ws-cost.md) covers stream migration, steady traffic and the cost of repeatedly opening and closing compressed connections.

## Wire behavior and limits

* [HTTP upgrade](../samples/Rill.WebSockets/WebSocketHandshake.cs) accepts a bodyless HTTP/1.1 GET within 8 KiB. It checks the host, upgrade tokens, version and 16-byte decoded key. Unsupported versions receive 426 with version 13. Malformed upgrades receive 400.
* [Framing](../samples/Rill.WebSockets/WebSocketFrame.cs) checks mandatory client masking, canonical lengths, opcodes, reserved bits, fragmentation and control sizes. Masking uses vector XOR where available and handles unaligned tails. A valid close echoes the status and reason. Protocol errors close with 1002, invalid UTF-8 with 1007 and excess size with 1009. The counter rejects text with 1003 and invalid sequence, short payload or sum overflow with 1008.
* Echo limits a message to 16 MiB of wire payload and 16 MiB after inflation. [Compression](../samples/Rill.WebSockets/WebSocketDeflate.cs) negotiates compatible `permessage-deflate` window sizes and context takeover options on echo only. The decoder checks up to 1 KiB of compressed input at a time, restores the sync-flush suffix at message end and validates the decoded data in 4 KiB pieces.
* Echo can forward the unmasked compressed blocks because the message stays unchanged and the two directions use compatible compression histories. An application that edits messages needs its own encoder or must decline compression. The counter declines it. This loopback sample omits TLS, authentication, origin policy, subprotocol selection and general HTTP routing.

## Conformance

The [hosted Autobahn run](https://github.com/davidfowl/rill/actions/runs/52209195132) exercised `/echo` in three groups. Its combined [per-case results](../benchmarks/results/websocket/cases.csv) matched the [original run](https://github.com/davidfowl/rill/actions/runs/52193595342/job/161398792458) across all 517 cases. There were **514 passes, three informational cases and zero failures**. Cases 7.1.6, 7.13.1 and 7.13.2 are informational. All 216 compression cases in groups 12 and 13 passed. The checker examines both message behavior and closing behavior.

[Parser and integration tests](../tests/Rill.Tests/WebSocketTests.cs) also exercise partial headers, mask offsets, split Unicode, malformed frames, fragmented counters and control frames. One test withholds reads during a 16 MiB echo, checks 100 updates on a second connection on the same worker, then verifies the entire echo. Another checks compressed messages that expand to exactly 16 MiB and one byte over the limit.

[Independent Node clients](../tests/interop.mjs) check messages including a binary echo larger than 1 MiB. Routine CI runs the sample tests on Linux, Windows and macOS. The full [Autobahn and performance workflow](../.github/workflows/websockets.yml) runs on demand on Linux.

```sh
dotnet build Rill.slnx -c Release
dotnet run --project tests/Rill.Tests -c Release --no-build
node tests/interop.mjs --samples

# Linux, Docker host networking and Node.js 24
bash scripts/autobahn.sh
```

The [runner](../scripts/autobahn.sh) runs three partitions to bound the lifetime of each test client. For each partition it starts Rill on an ephemeral loopback port, runs a digest-pinned Autobahn client in Docker and writes the client log, server log, raw index and CSV to a fresh directory under `artifacts/`. The checker verifies the exact case IDs and both behavior fields.

## CPU, allocation and memory measurements

See the [C# WebSocket cost study](ws-cost.md) for /state, TCP echo, compressed messages, resident memory and GC pressure. It includes x64 and Arm64 callback measurements and generated assembly.

## Earlier stateful workload

The earlier [paired benchmark](../scripts/compare-websockets.sh) compared the C# counter in [67159f4](https://github.com/davidfowl/rill/commit/67159f468d87540a7e534319c92f875711c0707a) and [153fa0b](https://github.com/davidfowl/rill/commit/153fa0b79f1196956f81a7d580525afc300cca9d). The [matched transport comparison](comparison.md) uses a separate shared native parser. This earlier experiment covered `/state` only.

Medians of four alternating rounds on each Linux host, with Native AOT, Server GC, batched ready events and the hierarchical wheel. Two client senders and two server workers ran on separate CPU pairs. The [x64 job](https://github.com/davidfowl/rill/actions/runs/52193441147/job/161398316121) had two physical Xeon 8573C cores with SMT. The [Arm64 job](https://github.com/davidfowl/rill/actions/runs/52193441147/job/161398316141) had four Neoverse N2 cores. Compare builds on the same host.

| Host and build | Saturated updates/s | Server CPU µs/update | Send p99 | Idle RSS at 4,096 |
|---|---:|---:|---:|---:|
| [x64](../benchmarks/results/websocket/x64/summary.md) before | 265,530 | 6.93 | 153 µs | 10.42 MiB |
| x64 after | 269,700 | 6.82 | 154 µs | 10.65 MiB |
| [Arm64](../benchmarks/results/websocket/arm64/summary.md) before | 199,360 | 7.81 | 204 µs | 8.55 MiB |
| Arm64 after | 199,960 | 7.82 | 202 µs | 8.69 MiB |

Saturation used shuffled connections, FIFO completions, 16 outstanding requests per sender and single refills. Four of 4,096 connections stayed silent and expired. All other connections made progress. Throughput differences changed sign across rounds on both hosts. The medians give little evidence of a speedup. Idle RSS increased by about 0.23 MiB on x64 and 0.14 MiB on Arm64. RSS includes the whole server process, including the system crypto mappings used for the upgrade, with a five-minute timer on each idle connection.

### What happens under overload

A separate trial scheduled 300,000 updates/s with pooled batches and refills of eight. Each trial used two seconds of warm-up, a 125 ms paced primer and a four-second measurement window. The rate counts replies verified by the cutoff. Scheduled p99 includes time queued before dispatch and the final drain.

| Host | Verified/s before → after | Scheduled p99 before → after |
|---|---:|---:|
| [x64 trials](../benchmarks/results/websocket/x64/pressure.csv) | 265,514 → 257,792 | 513.15 → 613.40 ms |
| [Arm64 trials](../benchmarks/results/websocket/arm64/pressure.csv) | 222,128 → 237,725 | 1,367.00 → 1,057.65 ms |

Both hosts fell behind. The x64 scheduled p99 worsened in all four pairs. The Arm64 result improved in three pairs. End-to-end latency misses the 500 µs target even though send-to-reply p99 looks low under saturation. These runs do not isolate the bottleneck between the senders, kernel and server.

### Worker allocations

The [x64 Native AOT probe](../benchmarks/results/websocket/workloads-x64/allocations.csv) checked 524,288 state updates per run across 4,096 live connections. Both workers recorded zero managed bytes during all three measured intervals, covering 1,572,864 updates. Each positive control registered 4,120 bytes. The [eight-client control](../benchmarks/results/websocket/standard-x64/allocations.csv) also recorded zero. This excludes startup, handshakes, client allocations and native memory. It says nothing about allocations for echo or compressed messages.

Reproduce on Linux with a full clone, .NET 11 Native AOT prerequisites, four available CPUs, at least 8,400 file descriptors and the Nettle development headers for the matched control.

```sh
bash scripts/compare-websockets.sh
MATCH_HANDSHAKE=nettle bash scripts/compare-allocations.sh standard
MATCH_HANDSHAKE=nettle bash scripts/compare-allocations.sh sample-workloads
```
