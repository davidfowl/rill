# WebSocket below or above async

There are two ways to give a WebSocket server an `async` API on Rill.

```text
callback -> async -> WebSocket     The WebSocket code is itself async and reads a byte stream.
callback -> WebSocket -> async     The WebSocket code is callbacks. Only whole messages are async.
```

**If the handler stays on Rill's worker, either order works.** Both stay within a few percent of plain callbacks on x64, and within 16% on Arm64.

**If the handler runs on the thread pool, put WebSocket below async.** With async at the bottom every message makes a round trip to the pool. With WebSocket at the bottom the handler stays on the pool and takes everything that has arrived, so pipelined traffic costs 4 to 5.5 times less CPU.

**The core did not have to change.** `Rill.Async` needed one fix. A supported way to write from another thread is the core feature most worth trying next. See [what had to change](#what-had-to-change).

## What the app sees

The second order can hide Rill completely. The [chat sample](../samples/Rill.WebSockets.Async/Program.cs) gets .NET's own `WebSocket`:

```csharp
using var server = new WebSocketServer(Echo, new Options { Port = 8082 });
Console.ReadLine();

static async Task Echo(WebSocket socket)
{
    var buffer = new byte[4096];
    while (true)
    {
        var message = await socket.ReceiveAsync(buffer.AsMemory(), CancellationToken.None);
        if (message.MessageType == WebSocketMessageType.Close) return;
        await socket.SendAsync(buffer.AsMemory(0, message.Count), message.MessageType, message.EndOfMessage, CancellationToken.None);
    }
}
```

| The handler can | callback → WebSocket → async | callback → async → WebSocket |
|---|---|---|
| Block a thread | Yes | No, it stalls every client on that worker |
| Use `ConfigureAwait(false)` | Yes | No, using the connection afterward throws |
| Send to another client's socket | Yes | No, only that client's own handler can |
| Send while waiting to receive | Yes | Only from its own handler's context |

```text
Your handler           thread pool   System.Net.WebSockets.WebSocket
RillWebSocket          thread pool   Adapts the standard type
MessageWebSocket       both          Hands batches of messages over and merges sends
IProtocol callbacks    Rill worker   Frames, pings and closes
```

An app that awaits every send still gets [most of the benefit of batching](#an-app-that-awaits-every-send). A send that Rill has not started yet is taken back and extended, so a burst still leaves in few writes.

## Where the code is

The [sample](../samples/Rill.WebSockets.Async) holds the app, the server and the [callback → WebSocket → async layer](../samples/Rill.WebSockets.Async/MessageWebSocket.cs). The other two stacks are in the benchmarks: [callbacks only](../benchmarks/Rill.Benchmarks/WebSocketCallback.cs) and [callback → async → WebSocket](../benchmarks/Rill.Benchmarks/WebSocketOverAsync.cs). None of this is a package. Each stack has its own read loop and buffers, tuned for its order. They share only small functions such as reading a frame header, unmasking and encoding a frame.

## How each one works

| | callback → async → WebSocket | callback → WebSocket → async |
|---|---|---|
| Parsing runs | In the handler's task | In `OnRead` |
| The connection can be used from | Its worker only | Any thread, with one receive and one send at a time |
| Pool work | Each message goes to the pool and comes back | The handler lives on the pool |
| While the handler is busy | Nothing is read. Pings wait and a disconnect goes unseen | Pings are answered, disconnects are seen and messages queue up to 64 KB |

In the second order the worker and the handler share no lock. Every buffer has one owner and changes owner by an atomic exchange. The worker leaves a batch of messages for the handler, and takes it back to add more if the handler has not collected it. A small state word says who may write to the socket.

## Results

Two workers and 24 clients on GitHub's 4-CPU runners, with the clients on the same machine. Each number is the median of six alternating runs. CPU is relative to plain callbacks in the same round, where a repeat of the callback server landed within 2.5%.

**A 16-byte echo, one message in flight per client**

| Stack | Handler | CPU x64 | CPU Arm64 | Messages/s x64 | p99 x64 |
|---|---|---:|---:|---:|---:|
| Callbacks only | Worker | 1.00 | 1.00 | 204K | 276 µs |
| Async → WebSocket | Worker | 1.04 | 1.14 | 197K | 258 µs |
| WebSocket → async | Worker | 1.02 | 1.06 | 197K | 248 µs |
| Async → WebSocket | Pool | 1.88 | 2.43 | 135K | 646 µs |
| WebSocket → async | Pool | 1.86 | 2.19 | 139K | 602 µs |
| WebSocket → async | Pool, sends from the pool | 1.36 | 1.63 | 167K | 838 µs |

**The same with eight in flight**

| Stack | Handler | CPU x64 | CPU Arm64 | Messages/s x64 |
|---|---|---:|---:|---:|
| Callbacks only | Worker | 1.00 | 1.00 | 483K |
| Async → WebSocket | Worker | 1.03 | 1.16 | 459K |
| WebSocket → async | Worker | 1.01 | 1.09 | 463K |
| Async → WebSocket | Pool | 7.67 | 10.66 | 153K |
| WebSocket → async | Pool | 1.85 | 1.95 | 382K |
| WebSocket → async | Pool, sends from the pool | 1.24 | 1.51 | 443K |

An echo is the worst case for the pool, because there is no work to spread out.

**When the pool pays for itself, x64**

| Stack | Handler | 20 µs of work, messages/s | 100 µs of work, messages/s | p99 when 1 in 256 messages blocks for 5 ms |
|---|---|---:|---:|---:|
| Callbacks only | Worker | 69K | 18.4K | 5.3 ms |
| Async → WebSocket | Worker | 65K | 18.0K | 5.3 ms |
| Async → WebSocket | Pool | 71K | 27.7K | 0.6 ms |
| WebSocket → async | Pool | 71K | 28.3K | 0.6 ms |
| WebSocket → async | Pool, sends from the pool | 98K | 32.5K | 0.8 ms |

Work on the two workers is limited to two cores. The pool can use the rest, so part of this gain is extra cores. More workers would also help with CPU work, but not with blocking: one blocked worker holds up every client on it. On Arm64 with 20 µs of work, only the version that sends from the pool beat callbacks (74K against 68K).

### An app that awaits every send

The rows above use a handler that knows about batches and flushes once for each. This one copies each message to its own buffer and awaits one send per message, as the chat sample does. CPU is relative to callbacks, x64 / Arm64, from [a later run](https://github.com/davidfowl/rill/actions/runs/52808534602) on a different x64 machine.

| Handler on the pool | 1 in flight | 8 in flight |
|---|---:|---:|
| Batches its own sends | 2.13 / 2.27 | 2.03 / 1.94 |
| Awaits every send | 2.21 / 2.37 | 2.08 / 2.10 |
| Batches, sends from the pool | 1.50 / 1.59 | 1.58 / 1.51 |
| Awaits every send, sends from the pool | 1.51 / 1.62 | **3.51 / 4.05** |

Sending from the pool helps an ordinary app that answers one message at a time and hurts it when messages arrive together. Going through the worker leaves time to merge sends, while a direct send makes one system call per message. These figures leave out the thin adapter to .NET's `WebSocket` type.

**Idle memory per connection**

| Stack | Heap |
|---|---:|
| Callbacks only | 0.1 KB |
| WebSocket → async | 1.0 KB, including a 256-byte message buffer it keeps |
| Async → WebSocket | 1.2 KB, or 1.3 KB with the pool |

## What had to change

**Core: nothing.** Two rules shaped the code.

- **Only the worker can write.** A pool handler hands its reply over and wakes the worker, which costs another thread switch. The fastest version avoids this by calling `send` on the raw socket from the pool, using about a quarter less CPU at one message in flight. It bypasses Rill's byte counts and turn budget, and it needs its own protection against the socket closing during the call. It relies on `DangerousGetSocketHandle` and an internal function, and it would not work with registered I/O on Windows. The sample does without it, so it performs like the plain "Pool" rows above. A supported cross-thread write could give pool-based layers this gain, but it has to merge sends too, or [ordinary apps get slower](#an-app-that-awaits-every-send) when messages arrive together.
- **`OnRead` cannot write unless it consumes input.** Another thread can queue a reply just as half a frame arrives. The layer has to leave that reply for the `OnWake` that follows. This is easy to get wrong, and relaxing it would help.

**`Rill.Async`: one fix, now in the package.** A library between a handler and its connection often completes its own `ValueTask` through the handler's context. That used to wait for another turn, by which time the input was gone. It now runs before the same turn ends. With eight messages in flight, CPU for such a helper fell by about 75% on x64 and Arm64, because replies can share a write again. A plain echo and an echo after pool work did not change measurably.

## Tradeoffs

**Async → WebSocket**
- The code is simple and single threaded. Existing stream-based protocol code ports easily.
- A slow handler stops its own client's pings, and does not see that client leave.
- Moving each message to the pool costs about 130 bytes of allocation when clients wait for each reply.

**WebSocket → async**
- A handler can push from any thread and can block without hurting other clients.
- The layer is much harder to write. One bug found under load let a handler's first message overtake the handshake reply.
- Handlers on the pool can run at the same time as each other, so state shared between connections needs protection.
- Up to 64 KB of messages can queue for each slow handler.

**All three stacks**
- The echo sends its replies once no more messages are waiting. That is what makes pipelining cheap, but the first reply waits for the rest of the batch. A handler that does slow work should send each reply at once.

**Sending from the pool**
- It uses the least CPU of the pool versions if the handler batches its sends, and much more if it does not and messages arrive together.
- Its p99 for the plain echo with one message in flight was the highest in the first run.
- Closing a connection waits for a send in progress on another thread.

## Limits of this comparison

- Linux epoll only. The tests also pass on Windows and macOS, but nothing was timed there.
- Clients share the machine with the server, so throughput is not a capacity figure. CPU per message is the better comparison.
- No compression, no idle timeouts, and a frame has to fit in `MaxInputBytes`.

Run it with `scripts/async-cost.sh ws`, `ws-work`, `ws-turn` or `ws-detail`. These numbers are from [this run](https://github.com/davidfowl/rill/actions/runs/52797259513).
