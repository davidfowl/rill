# Rill samples

Run each server from the repository root with .NET 10. All bind to IPv4 loopback. Press Enter in the server terminal to stop. The four servers below accept optional arguments in order for port, policy and worker count. Use port `0` for an OS-assigned port. The defaults are `Balanced` and two workers. Each server requests Server GC.

The sample projects reference only Rill and the .NET runtime. The benchmark and Native AOT hosts [link the HTTP, Redis and WebSocket protocol files](Protocols.props). Those three samples use a [common frame handler](Common/ProtocolDriver.cs) to consume input, submit one response and reset a five-minute connection deadline on each complete frame. The benchmark selects its idle timeout separately.

These are narrow wire protocols for local experiments. They omit production features including TLS, authentication and general request validation. The Redis example implements a subset of RESP. It has no database or mutation commands.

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

The [server](Rill.WebSockets/Program.cs) uses the hierarchical wheel for idle deadlines. Connect to `/state` and send a masked binary message with two signed 64-bit big-endian integers. The [protocol](Rill.WebSockets/WebSocketProtocol.cs) expects a sequence starting at one and a delta. The reply contains the sequence and the updated total for that connection. The sample supports ping and close, with unfragmented frames only.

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

## Run the sample checks

These commands launch the actual sample binaries on ephemeral ports, verify responses with independent clients and stop the servers.

```sh
dotnet build Rill.slnx -c Release
node tests/interop.mjs --samples
```

The [line echo sample](Rill.Echo/Program.cs) is the smallest introduction to callbacks, timer cancellation on close and reuse of an output buffer.
