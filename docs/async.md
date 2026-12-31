# Async handlers

`Rill.Async` runs one async method per connection. The method starts when a client connects and the connection closes when it returns. It is an ordinary `IProtocol<TState>` that uses only Rill's public API.

[Buffers](#who-owns-a-buffer) · [Reading](#reading) · [Writing](#writing) · [Timeouts](#timeouts-and-cancellation) · [Outside work](#outside-work) · [Closing and errors](#closing-and-errors) · [Tradeoffs](#tradeoffs) · [Cost](#cost) · [From callbacks](#coming-from-callbacks)

```csharp
using System.Buffers;
using Rill;
using Rill.Async;

using var server = new AsyncServer(Echo, new Options { Port = 8080 });
Console.ReadLine();

static async Task Echo(AsyncConnection c)
{
    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
    while (await c.ReadAsync(timeout.Token))
    {
        int length = c.Input.IndexOf((byte)'\n') + 1;
        if (length == 0) continue; // Wait for the rest of the line.
        // Rent after the read, so a connection waiting for input holds no buffer.
        byte[] reply = ArrayPool<byte>.Shared.Rent(length);
        try
        {
            c.Input[..length].CopyTo(reply);
            c.Consume(length);
            timeout.CancelAfter(TimeSpan.FromSeconds(30)); // Restart the idle timeout.
            await c.WriteAsync(reply.AsMemory(0, length), timeout.Token);
        }
        finally { ArrayPool<byte>.Shared.Return(reply); }
    }
}
```

## Who owns a buffer

Whoever allocates a buffer owns it. The other side borrows it for a set time. Nothing is copied to extend that time.

| Data | Owner | Borrowed by | Until |
|---|---|---|---|
| `c.Input` | Rill | Your handler | Your next `await` |
| The buffer you pass to `WriteAsync` | You | Rill | The `await` on that write finishes, even if it throws |

- **Copy input you want to keep.** The compiler stops a span from crossing an `await`, so most mistakes here do not compile.
- **Leave a buffer alone while it is being written.** Nothing checks this. If you change it or return it to a pool too early, the client can receive the wrong bytes, or another connection's.

An idle connection holds no input buffer. Anything your handler keeps in a local while it waits does stay in memory, so rent buffers after the read as the example does.

## Reading

`await c.ReadAsync()` returns true when there is input and false when the connection has closed.

- **Call `Consume(n)` for the bytes you have handled**, before awaiting anything else.
- **If you consume nothing, the next read waits for more bytes.** That is how to wait for the rest of a message. `MaxInputBytes` limits how much can build up, and a message that never fits closes the connection.
- **If you consume part of the input, the rest comes back from the next read.** Several messages that arrived together need no special handling.
- **Rill reads only while your handler is waiting for a read.** A handler that is busy slows its own client and nobody else.

`c.Input` is empty after you await a write, a delay or outside work. Read again to get the rest.

## Writing

`await c.WriteAsync(buffer)` finishes when the kernel has accepted every byte. After that the buffer is yours to change, reuse or return.

```csharp
await c.WriteAsync(buffer);
buffer[0] = (byte)'b'; // Safe. Rill is done with it.
await c.WriteAsync(buffer);
```

- **Accepted does not mean received.** The kernel has its own copy of the bytes, but the client may not have read them. If you need to know, have the client reply.
- **A slow client makes the wait longer.** Rill keeps your buffer and sends the rest when there is room. This is the backpressure.
- **One write can be pending at a time.** Starting another before the first finishes throws `InvalidOperationException`.
- **A failed write also ends the loan.** The exception arrives after Rill has stopped using the buffer, so returning it to a pool in a `finally` is safe.
- **Any size works.** Rill sends a buffer larger than `MaxResponseBytes` in several pieces.

To prepare the next message while one is being sent, use two buffers. Await each write exactly once.

```csharp
ValueTask sending = c.WriteAsync(current);
Fill(next); // Runs before the send. Do not touch current here.
await sending;
(current, next) = (next, current);
```

## Timeouts and cancellation

Nothing times out by default. Reads, writes and delays take a `CancellationToken`, so an idle timeout is a `CancellationTokenSource` that you restart with `CancelAfter`, as in the first example. A wait that does not receive the token is not covered.

| Cancelled while waiting for | What happens |
|---|---|
| A read or a delay | The await throws `OperationCanceledException`. The connection stays usable and no input is lost |
| A write | The connection is aborted, because the client may already have part of the message. Then the await throws |
| Nothing, because the token was already cancelled | The await throws. Nothing is sent and the connection stays usable |

Catch the exception to say goodbye before closing:

```csharp
using var idle = new CancellationTokenSource(TimeSpan.FromSeconds(30));
try
{
    if (!await c.ReadAsync(idle.Token)) return;
}
catch (OperationCanceledException) when (idle.IsCancellationRequested)
{
    await c.WriteAsync("timed out\n"u8.ToArray());
    return;
}
```

`await c.DelayAsync(duration)` waits on the connection's own timer. `Task.Delay` works too, but costs a thread hop and an allocation.

## Outside work

Await anything: a database call, `HttpClient`, `Task.Run`. The handler resumes on its connection afterward, so its own state needs no locks.

```csharp
string value = await LoadAsync(key, timeout.Token);
await c.WriteAsync(Encoding.UTF8.GetBytes(value), timeout.Token);
```

- **Do not block.** The handler runs on a worker thread that serves many connections. `Thread.Sleep`, `.Result` and long computation stall all of them. Use `Task.Run` for slow synchronous work.
- **A client that leaves goes unnoticed** until the next read or write, because the handler is not reading. Pass a token with a timeout so the work cannot outlive its use by long.
- **Do not use `ConfigureAwait(false)` in the handler.** It leaves the connection, and using the connection afterward throws `InvalidOperationException`. Libraries that use it internally are fine.
- **Helper methods can await the connection too.** The handler continues in the same turn when a helper finishes, so a protocol layer on top costs little. For a protocol whose messages are handled on the thread pool, [put that layer below async](websocket-models.md) instead.
- **State shared between connections still needs synchronization.** Handlers for different connections run in parallel.

## Closing and errors

| Event | Result |
|---|---|
| The handler returns | Pending output is sent, then the connection closes |
| The handler throws | The connection closes and `Stats.Faults` goes up. `TakeFault` returns the exception if you set `Options.CaptureFaults` |
| A cancellation escapes the handler | The connection is aborted. It is not counted as a fault |
| `c.Abort()` | Unsent output is dropped and the connection closes at once |
| The client disconnects | A read returns false. A write throws `ConnectionClosedException`, which is not a fault if it escapes |
| The server is disposed | The same as a disconnect, for every connection |

`c.Closed` is cancelled when the connection ends, whatever the reason. Pass it to outside work that has no timeout of its own. While the handler waits on outside work, a client that leaves does not cancel it, as [described above](#outside-work).

- **A cancellation from your own dependencies looks the same as a timeout.** An `HttpClient` timeout that escapes closes the connection without a fault. Catch it if you want it counted.
- **Code can still run after the connection closes.** If the handler was waiting on outside work, the rest of it runs on the thread pool. An exception thrown there reaches `TaskScheduler.UnobservedTaskException` and not `Stats.Faults`.

## Tradeoffs

Each of these was a choice, and each has a cost.

| Choice | What it buys | What it costs |
|---|---|---|
| Handlers run on the worker thread | No thread hop for socket work. No locks for connection state | Blocking code stalls every connection on that worker |
| Reads stop while a write is stalled | Bounded memory per connection. Ordered replies | A client's cancel or close is not seen until it drains. If both sides only send, both can stall |
| Reads happen only when the handler asks | A slow handler slows its own client | A handler waiting on outside work does not see the client leave |
| Input is borrowed until the next await | No copy, and no buffer for an idle connection | Copy what you need to keep |
| Output is borrowed until the write finishes | No copy | The buffer cannot be reused earlier, and nothing checks that |
| Timeouts use `CancellationToken` | Standard .NET code. Tokens combine and flow into library calls | About 290 B for each connection with a timeout. Only waits that receive the token are covered |
| Completions are reused | Reads and writes allocate nothing | Await each `ValueTask` once, and only from the handler |

A read and a write can both be pending. Only a stalled write holds reads back.

## Cost

Compared with callbacks, async handlers use about 4-8% more server CPU for small requests and about the same for 128 KB responses. An idle connection takes about 945 B with a timeout, against 155 B. [What async handlers cost](async-cost.md) has the measurements, where the memory goes and how to run the comparison. The package README explains [why callbacks are leaner](../src/Rill.Async/README.md#why-the-layer-below-is-leaner).

## Coming from callbacks

| Protocol | Async handler |
|---|---|
| `OnOpen` | The handler starts |
| `OnRead` with a borrowed span | `await c.ReadAsync()` returns true, then read `c.Input` |
| Return without consuming | Call `ReadAsync` again |
| `Write`, then `OnWritable` | `await c.WriteAsync(buffer)` |
| `PauseReads` and `ResumeReads` | Automatic |
| `OnTimer` | `await c.DelayAsync(...)`, or a `CancellationTokenSource` |
| `GetWaker` and `OnWake` | `await` anything else |
| `OnClose` | `ReadAsync` returns false, `WriteAsync` throws, `c.Closed` is cancelled |
| `Close` | Return from the handler |
| A thrown callback | A thrown handler |

`WriteShared`, the native socket handle and custom timer IDs are available only to callbacks.
