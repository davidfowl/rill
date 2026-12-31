# Rill samples

Run each server from the repository root with .NET 11. All bind to IPv4 loopback. Press Enter in the server terminal to stop. The four servers below accept optional arguments in order for port, policy and worker count. Use port `0` for an OS-assigned port. The defaults are `Balanced` and two workers. Each server requests Server GC.

The sample projects reference only Rill and the .NET runtime. The benchmark and Native AOT hosts [link the HTTP, Redis and WebSocket protocol files](Protocols.props). HTTP and Redis use a [common frame handler](Common/ProtocolDriver.cs). WebSocket submits a borrowed array range directly. Each server refreshes an idle deadline as it makes progress. The benchmark selects its own timeout.

These are narrow wire protocols for local experiments. They omit production features including TLS, authentication and general request validation. The Redis example implements a subset of RESP. It has no database or mutation commands.

## Inspect a running sample

Type `stats` and press Enter in the server terminal. Send a request, then type `stats` again. The [console thread](Common/SampleConsole.cs) reads the public counters. No protocol handler writes logs, opens a monitoring port or waits for the terminal. A blank line or end of input stops the server.

* Compare `turns`, `read_bytes` and `written_bytes` between snapshots. These are cumulative. One turn can consume multiple messages or part of one.
* `runnable` counts queued connections. A worker can have zero queued connections while it is blocked inside a callback. New traffic can be waiting in the kernel until that callback returns. See the [blocked worker test](../tests/Rill.Tests/Tests.cs).
* `outstanding_io=-` indicates a readiness backend. On IOCP and io_uring it counts operations awaiting retirement. An idle receive can stay outstanding for the connection lifetime.
* `wake_in_ms` is the time to the next scheduled timer wake. A negative value means that time has passed. A wheel wake can move timers between levels without firing a callback. A dash means no scheduled wake.

The samples enable [fault capture](../docs/architecture.md#investigate-a-fault). If an isolated exception occurred, `stats` consumes one sample and prints its source, connection ID when available, managed thread ID, Stopwatch timestamp and exception type. The console leaves out exception messages and stacks. Other exceptions still increase `faults` while that sample is pending. For unexpected disconnects without an exception, record the protocol phase and `connection.Id` in the application. The runtime counters cannot distinguish peer EOF, a socket error or an application close on a specific stream.

## Streaming RESP

The [bulk string server](Rill.Bulk/Program.cs) counts line feeds in a binary payload. Each request is a standalone RESP bulk string, `$<byte count>\r\n<payload>\r\n`. Each reply is a RESP integer. The [parser](Rill.Bulk/BulkProtocol.cs) accepts lengths from 0 to 1,048,576 in up to seven decimal digits. A connection has 30 seconds from opening or the previous complete frame to finish the next one.

```sh
dotnet run --project samples/Rill.Bulk -c Release -- 6380 Balanced 2
```

In a second terminal, send a five-byte body followed by an empty one. Expect `:2` and `:0`.

```sh
printf '$5\r\na\nb\nc\r\n$0\r\n\r\n' | nc -w 1 127.0.0.1 6380
```

```mermaid
stateDiagram-v2
    [*] --> Header
    Header --> Header: Wait for CRLF and keep the prefix
    Header --> Payload: Consume header with positive length
    Header --> Trailer: Consume header with zero length
    Payload --> Payload: Count and consume a partial chunk
    Payload --> Trailer: Consume the last body byte
    Trailer --> Trailer: Keep a lone CR
    Trailer --> Header: Consume CRLF, write count and renew deadline
```

TCP can split that stream anywhere. Here is one possible sequence, with the state shown after Rill processes each arrival.

| New bytes | Next state | What the parser keeps |
|---|---|---|
| `$5\r` | Header | All three bytes stay buffered until the LF arrives. |
| `\na\n` | Payload | The header is complete. Consume two payload bytes, leaving three to go and one LF counted. |
| `b\nc\r` | Trailer | The payload is complete with two LFs. Leave the final CR buffered. |
| `\n$0\r\n\r\n` | Header | Validate the trailer and write `:2`. Once the write drains, process the empty frame and write `:0`. |

Each `OnRead` performs one step. `Consume(n)` lets Rill present any remaining bytes again immediately. A plain return with zero consumed asks for more input. Only the header and trailer ever need to be retained. The 256-byte input limit works even for a 1 MiB payload because the parser counts each body chunk and releases it.

The frame deadline stays armed while the parser waits. A peer sending a byte every few seconds cannot keep the connection alive indefinitely. Only a complete trailer replaces the deadline. If the timer fires first, `OnTimer` aborts the connection. The [tests](../tests/Rill.Tests/BulkTests.cs) check the timer after every prefix, all 1,024 partitions of this frame and real TCP disconnects during each phase. They also alternate two TCP connections on one worker under every scheduling policy. Both streams stop halfway through a trailer, then finish in reverse order with another frame already queued. Each response must reflect its own stream.

## HTTP/1.1

[Start the server](Rill.Http/Program.cs) and inspect the [request and response code](Rill.Http/HttpProtocol.cs). In another terminal fetch a quick health response or a deterministic 1 MiB object. Keep-alive is the default. The [incremental HTTP/1.1 parser](Rill.Http/HttpRequest.cs) accepts origin-form GETs, requires one Host field and limits the request line plus headers to 8 KiB. It rejects nonzero or repeated Content-Length and any Transfer-Encoding. It does not implement request bodies, upgrades or general URI and authority validation.

```sh
dotnet run --project samples/Rill.Http -c Release -- 8080 Balanced 2
```

```sh
curl http://127.0.0.1:8080/probe
curl -o object.bin http://127.0.0.1:8080/object
```

## Redis GET over RESP

The [server](Rill.Redis/Program.cs) handles uppercase GET for exactly three decimal digits from `000` to `999`. Each key maps to a fixed 64-byte binary value. The [parser](Rill.Redis/RedisProtocol.cs) assembles up to 16 replies per batch into a connection-owned array. Try another port if Redis is already running.

```sh
dotnet run --project samples/Rill.Redis -c Release -- 6379 Steal 2
```

```sh
redis-cli -h 127.0.0.1 -p 6379 GET 042
```

## Stateful WebSocket

The [server](Rill.WebSockets/Program.cs) uses the hierarchical wheel for five-minute idle deadlines. Both endpoints accept masked WebSocket frames and handle control frames between fragments.

* `/state` takes a 16-byte binary message with a sequence number starting at one and a signed delta. Both are signed 64-bit big-endian integers. The reply contains the sequence and the updated sum for this connection. Fragmentation preserves the same message boundary. An invalid sequence or sum overflow closes with code 1008. When several complete updates arrive together, the server can [send up to seven separate replies in one write](../docs/counter-bursts.md).
* `/echo` and `/` echo text and binary messages, including empty messages. The server validates UTF-8 across fragments and negotiates compatible `permessage-deflate` offers. It limits messages to 16 MiB and can send several frames per message.

See the [protocol walkthrough](../docs/websocket.md) for partial input, output lifetime, limits, compression and Autobahn tests.

```sh
dotnet run --project samples/Rill.WebSockets -c Release -- 8081 Balanced 2
```

Run this client with Node 24. It prints `1n 42n`.

```js
const socket = new WebSocket('ws://127.0.0.1:8081/state')
socket.binaryType = 'arraybuffer'
socket.onopen = () => {
  const frame = new DataView(new ArrayBuffer(16))
  frame.setBigInt64(0, 1n)
  frame.setBigInt64(8, 42n)
  socket.send(frame.buffer)
}
socket.onmessage = ({ data }) => {
  const reply = new DataView(data)
  console.log(reply.getBigInt64(0), reply.getBigInt64(8))
  socket.close(1000)
}
```

## WebSocket chat

A [hello world chat](Rill.WebSockets.Async/Program.cs) written against .NET's standard `System.Net.WebSockets.WebSocket`. The handler runs on the thread pool, so it can block, use any library and send to other clients. Rill's callbacks handle frames, pings and closes underneath.

```sh
dotnet run --project samples/Rill.WebSockets.Async -c Release
```

Then open [chat.html](Rill.WebSockets.Async/chat.html) in two browser tabs. Add `-- 8082 Channels` or `-- 8082 RillAsync` to run the same app on other layers: messages passed from the callbacks through a `Channel`, or WebSocket built on [Rill.Async](../docs/async.md). To write your own app, change the handler in `Program.cs`. [WebSocketServer.cs](Rill.WebSockets.Async/WebSocketServer.cs) is the programming model and [MessageWebSocket.cs](Rill.WebSockets.Async/MessageWebSocket.cs), [ChannelMessageSocket.cs](Rill.WebSockets.Async/ChannelMessageSocket.cs) and [AsyncMessageSocket.cs](Rill.WebSockets.Async/AsyncMessageSocket.cs) are the layers it can run on. A message has to fit in 1 MiB and a frame in `MaxInputBytes`. There is no compression, no idle timeout and no choice of URL path yet: only `/`, `/echo` and `/state` connect. See [the comparison](../docs/websocket-models.md) for what this costs.

## Run the sample checks

For WebSocket conformance on Linux, build the sample and run `bash scripts/autobahn.sh` with Docker and Node.js 24. The suite runs against an ephemeral loopback port.

These commands launch the actual sample binaries on ephemeral ports, verify responses with independent clients and stop the servers.

```sh
dotnet build Rill.slnx -c Release
node tests/interop.mjs --samples
```

The [line echo sample](Rill.Echo/Program.cs) is the smallest introduction to callbacks, timer cancellation on close and reuse of an output buffer. The [async version](Rill.Async/Program.cs) writes the same server as one loop with [Rill.Async](../docs/async.md).
