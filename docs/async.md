# Async handlers

`Rill.Async` hides the callback model. You write one async method per connection. The layer is an ordinary `IProtocol<TState>` that uses only Rill's public API.

```csharp
using var server = new AsyncServer(Echo, new Options { Port = 8080 });

static async Task Echo(AsyncConnection c)
{
    var reply = new byte[4096];
    c.SetDeadline(TimeSpan.FromSeconds(30));
    while (await c.ReadAsync())
    {
        int length = c.Input.IndexOf((byte)'\n') + 1;
        if (length == 0) continue;
        c.Input[..length].CopyTo(reply);
        c.Consume(length);
        c.SetDeadline(TimeSpan.FromSeconds(30));
        await c.WriteAsync(reply.AsMemory(0, length));
    }
}
```

## How callbacks map to awaits

| Protocol | Async handler |
|---|---|
| `OnOpen` | The handler starts |
| `OnRead` with a borrowed span | `await c.ReadAsync()` returns true, then read `c.Input` |
| Return without consuming | Call `ReadAsync` again. It waits for more bytes |
| `Write`, then `OnWritable` | `await c.WriteAsync(buffer)` |
| `PauseReads` and `ResumeReads` | Automatic. Rill reads only while the handler has a read pending |
| `OnTimer` | `await c.DelayAsync(...)` or `c.SetDeadline(...)` |
| `GetWaker` and `OnWake` | `await` anything else, such as `Task.Delay` or a database call |
| `OnClose` | `ReadAsync` returns false, `WriteAsync` throws `ConnectionClosedException`, `c.Closed` is cancelled |
| `Close` | Return from the handler |
| A thrown callback | A thrown handler. It counts as a fault and closes that connection |

## Rules

- Handler code runs in the connection's turns, one piece at a time. Its own state needs no locks. State shared between connections does.
- **Do not block.** The handler runs on the worker thread, so blocking stalls every connection there. Use `Task.Run` for slow synchronous work.
- `c.Input` is valid until the next await. The compiler stops you from keeping the span across one. Consume bytes before awaiting anything else.
- The buffer passed to `WriteAsync` is borrowed, not copied. Leave it unchanged until the await completes. Writes above `MaxResponseBytes` are sent in chunks.
- `ConfigureAwait(false)` in the handler leaves the connection. Using the connection from there throws `InvalidOperationException`. Libraries that use it internally are fine.
- One read, one write and one delay can be pending at a time. Await each `ValueTask` once.
- A handler waiting on something other than the socket does not read, so it does not notice that the peer has left until its next read or write.
- Nothing times out by default. `SetDeadline` aborts the connection unless it is refreshed. It covers idle peers, stalled writes and slow handler work.
- After the connection closes there are no more turns. If the handler is still waiting on other work, the rest of it runs on the thread pool. An exception thrown there reaches `TaskScheduler.UnobservedTaskException`, not `Stats.Faults`.

## What it adds

These costs follow from the code. They have not been measured.

- Each connection has objects for the connection, its scheduler, two reusable operations and the handler's state machine.
- Each callback sets and restores the `SynchronizationContext`. A read or write that waits suspends and resumes the handler.
- Reads and writes reuse their completion objects.
- An await on outside work crosses threads. It takes a queue entry and, unless one is already pending, a wake of the worker. Reads pause meanwhile, so readiness polling also has to remove and restore the socket's interest.

## Compare the models

The benchmark server hosts the same HTTP, Redis and WebSocket parsers under either model. `RILL_API=async` and `async-timed` pair with `inline` and `inline-timed`.

```sh
RILL_API=async-timed node tests/interop.mjs
RILL_API=async-timed dotnet benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll bench 1 2 3 2 all Balanced
```
