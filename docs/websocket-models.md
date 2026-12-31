# WebSocket below or above async

There are two ways to give a WebSocket server an `async` API on Rill.

```text
callback -> async -> WebSocket     The WebSocket code is itself async and reads a byte stream.
callback -> WebSocket -> async     The WebSocket code is callbacks. Only whole messages are async.
```

**If the handler stays on Rill's worker, either order works.** Both stay within a few percent of plain callbacks on x64, and within 16% on Arm64.

**If the handler runs on the thread pool, put WebSocket below async.** The simple way to build on async sends every message on a round trip to the pool. Adding channels avoids the round trip, and then [the same app](#an-app-that-awaits-every-send) costs 20% to 50% more CPU than with WebSocket at the bottom. With WebSocket at the bottom the handler stays on the pool and takes everything that has arrived, so pipelined traffic costs 4 to 5.5 times less CPU than those round trips.

**One thing was missing from the core: a way to send from another thread.** Everything here first worked without it. Rill now has [`ConnectionOutput`](protocol.md), and a message layer on a channel and `ConnectionOutput` costs about as much CPU as the hand-written one with half the code. See [what had to change](#what-had-to-change).

## What the app sees

The [chat sample](../samples/Rill.WebSockets.Async/Program.cs) gets .NET's own `WebSocket` and runs on the thread pool. It can block, use `ConfigureAwait(false)` and send to another client's socket. It runs unchanged on every layer below, and one argument picks which:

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

Pass `WebSocketLayers.Channels` or `WebSocketLayers.RillAsync` to `WebSocketServer` for the others.

| Layer | callback → WebSocket → async | callback → async → WebSocket |
|---|---|---|
| Your handler, on the pool | `System.Net.WebSockets.WebSocket` | The same |
| Adapts the standard type | [RillWebSocket](../samples/Rill.WebSockets.Async/WebSocketServer.cs) | The same |
| WebSocket | [MessageWebSocket](../samples/Rill.WebSockets.Async/MessageWebSocket.cs), about 500 lines of callbacks and lock-free handoff | [AsyncMessageSocket](../samples/Rill.WebSockets.Async/AsyncMessageSocket.cs), about 250 lines of async code |
| Below that | Rill callbacks | `Rill.Async`, then Rill callbacks |

**There is a middle way.** [ChannelMessageSocket](../samples/Rill.WebSockets.Async/ChannelMessageSocket.cs) parses in callbacks like the first column, but `OnRead` puts each message on a `Channel` and replies go out through Rill's `ConnectionOutput`. It replaces the hand-written handoff with two ready-made types, in about 250 lines.

A `Rill.Async` connection can only be used on its own worker. To let the app run anywhere, `AsyncMessageSocket` keeps a read loop and a write loop with the connection and joins them to the app with two channels. That also means that pings and disconnects are handled while the app is busy.

An app that awaits every send still gets [most of the benefit of batching](#an-app-that-awaits-every-send). A send that Rill has not started yet is taken back and extended, so a burst still leaves in few writes.

## Where the code is

The [sample](../samples/Rill.WebSockets.Async) holds the app, the server, the [callback → WebSocket → async layer](../samples/Rill.WebSockets.Async/MessageWebSocket.cs) and the [callback → async → WebSocket layer](../samples/Rill.WebSockets.Async/AsyncMessageSocket.cs). The benchmarks have [callbacks only](../benchmarks/Rill.Benchmarks/WebSocketCallback.cs) and a [leaner async version without channels](../benchmarks/Rill.Benchmarks/WebSocketOverAsync.cs), whose handler has to stay on the worker or make a round trip to the pool for each message. That is the "Async → WebSocket" in the tables below unless they say otherwise. None of this is a package. Each stack has its own read loop and buffers, tuned for its order. They share only small functions such as reading a frame header, unmasking and encoding a frame.

## How each one works

The async column describes the leaner version without channels.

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

**These rows are from before `ConnectionOutput`.** `Channels` then sent its replies back on a second channel. [The current numbers](#with-connectionoutput) follow.

The rows above use a handler that knows about batches and flushes once for each. This one copies each message to its own buffer and awaits one send per message, as the chat sample does. CPU is relative to callbacks, x64 / Arm64, from [a later run](https://github.com/davidfowl/rill/actions/runs/52932233595) on different machines.

| Layers, with the handler on the pool | 1 in flight | 8 in flight |
|---|---:|---:|
| `Callbacks`: WebSocket → async, hand-written handoff | 2.31 / 2.36 | 2.14 / 2.33 |
| `Channels`: WebSocket → channel → async | 2.60 / 2.76 | 2.79 / 3.32 |
| `RillAsync`: async → WebSocket, with channels | 2.78 / 2.94 | 2.64 / 3.04 |
| `Callbacks`, with sends from the pool | 1.58 / 1.55 | **3.50 / 3.86** |

**The hand-written handoff is the cheapest for an ordinary app.** Compared with it in the same rounds:

| | CPU, 1 in flight | CPU, 8 in flight | Messages/s | Idle connection |
|---|---:|---:|---:|---:|
| `Channels` | +16% / +16% | +34% / +40% | 10% to 18% fewer | 2.9 KB |
| `RillAsync` | +21% / +25% | +23% / +29% | 10% to 15% fewer | 4.3 KB |

The handoff takes 1.0 KB when idle. None of these count the app's own 4 KB buffer. An [earlier run](https://github.com/davidfowl/rill/actions/runs/52812088868) put `RillAsync` with eight in flight on Arm64 about 50% above the handoff, so expect that figure to move.

`Channels` writes one channel item and rents one buffer for each message. `RillAsync` puts everything from one read in a single item, and so does the hand-written handoff. That is the likely reason `Channels` falls behind when messages arrive together. In return for the cost, both are a little over half the code, with no lock-free handoff to get right.

Sending from the pool helps an ordinary app that answers one message at a time and hurts it when messages arrive together. Going through the worker leaves time to merge sends, while a direct send makes one system call per message. These figures leave out the thin adapter to .NET's `WebSocket` type.

#### With ConnectionOutput

`Channels` now replies through `ConnectionOutput`, which writes on the sender's thread when nothing else is waiting. CPU and messages per second are relative to the hand-written handoff, x64 / Arm64, from [this run](https://github.com/davidfowl/rill/actions/runs/52936169745).

| `Channels` | CPU, 1 in flight | CPU, 8 in flight | Messages/s, 1 | Messages/s, 8 |
|---|---:|---:|---:|---:|
| Replies on a second channel | +11% / +13% | +18% / +36% | not listed | not listed |
| Replies through `ConnectionOutput` | **-16% / -22%** | +11% / +13% | +19% / +20% | -6% / -6% |

It beats the hand-written handoff when clients wait for each reply, because it skips the switch back to the worker. It falls a little behind when messages arrive together, where the handoff moves a whole batch at once and the channel moves one message. An idle connection holds 0.8 KB less than with two channels.

**Idle memory per connection, before `ConnectionOutput`**

| Stack | Heap |
|---|---:|
| Callbacks only | 0.1 KB |
| WebSocket → async | 1.0 KB, including a 256-byte message buffer it keeps |
| Async → WebSocket | 1.2 KB, or 1.3 KB with the pool |
| WebSocket → channel → async | 2.9 KB |
| Async → WebSocket with channels | 4.3 KB |

## What had to change

**Core: `ConnectionOutput`.** The layers were first built without any change to the core. Two rules shaped them.

- **Only the worker could write.** A pool handler hands its reply over and wakes the worker, which costs another thread switch. The fastest version avoids this by calling `send` on the raw socket from the pool, using about a quarter less CPU at one message in flight. It bypasses Rill's byte counts and turn budget, and it needs its own protection against the socket closing during the call. It relies on `DangerousGetSocketHandle` and an internal function, and it would not work with registered I/O on Windows. The sample does without it, so it performs like the plain "Pool" rows above. `ConnectionOutput` is the supported version. It writes from the calling thread when it can, merges sends that arrive while a write is going on, and goes back to the worker where a direct write isn't possible.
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
