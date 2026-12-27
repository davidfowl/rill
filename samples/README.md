# Rill samples

Run each server from the repository root with .NET 10. All bind to IPv4 loopback. Press Enter in the server terminal to stop. The three workload servers accept optional arguments in order for port, policy and worker count. Use port `0` for an OS-assigned port. The defaults are `Balanced` and two workers. Each server requests Server GC.

The sample projects reference only Rill and the .NET runtime. The benchmark and Native AOT hosts [link the same protocol files](Protocols.props). The [common frame handler](Common/ProtocolDriver.cs) consumes input, submits one response and resets a five-minute connection deadline on each complete frame. The benchmark selects its idle timeout separately.

These are narrow wire protocols for local experiments. They omit production features including TLS, authentication and general request validation. The Redis example implements a subset of RESP. It has no database or mutation commands.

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

## Run all three checks

These commands launch the actual sample binaries on ephemeral ports, verify responses with independent clients and stop the servers.

```sh
dotnet build Rill.slnx -c Release
node tests/interop.mjs --samples
```

The [line echo sample](Rill.Echo/Program.cs) is the smallest introduction to callbacks, timer cancellation on close and reuse of an output buffer.
