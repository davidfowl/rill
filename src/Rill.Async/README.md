# Rill.Async

**Write a TCP server as one async method per connection.** Rill.Async runs ordinary `async`/`await` handlers on [Rill](https://github.com/davidfowl/rill), an experimental TCP runtime for .NET 11. You get sequential code and automatic backpressure. Reads and writes allocate nothing.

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

## What you get

- **Plain C#.** Loops, locals and `try`/`finally` instead of a state machine written by hand. Return from the method to close the connection.
- **Backpressure by default.** Rill reads only while the handler has a read pending. `WriteAsync` completes when the kernel has taken every byte.
- **No locks for connection state.** One piece of a handler runs at a time. `await` a database call or `Task.Run` and the handler still resumes on its connection.
- **No copies.** You parse input in place and Rill sends straight from your buffer.
- **Standard cancellation.** Reads, writes and delays take a `CancellationToken`. Idle timeouts are `CancelAfter`. Pass the same token to your database call. `c.Closed` is cancelled when the connection closes.

## Who owns a buffer

| Data | Owner | Borrowed by | Until |
|---|---|---|---|
| `c.Input` | Rill | Your handler | Your next `await` |
| The buffer you pass to `WriteAsync` | You | Rill | The `await` on that write finishes, even if it throws |

`WriteAsync` finishes when the kernel has accepted every byte. After that you can change the buffer, reuse it or return it to a pool. It does not mean the client has read the bytes.

**Do not touch a buffer while it is being written.** The compiler catches most mistakes with input, but nothing catches this one. The client would receive the wrong bytes.

## Why the layer below is leaner

Rill itself has no tasks, continuations or handler objects. A protocol is a struct with static callbacks. Rill.Async is one such protocol and uses only the public API.

| | Callbacks | Rill.Async needs |
|---|---|---|
| **Waiting** | Return from the callback. Nothing is suspended | A suspended method, resumed through a stored continuation |
| **State** | A struct stored inline in the connection's slot | A state machine and connection objects on the heap |
| **Calls** | Static methods on a struct type, which the JIT compiles for each protocol and can inline | Delegate calls to resume the handler |
| **Outside work** | The protocol asks for a wake and gets `OnWake` | A `SynchronizationContext` that brings any `await` back to the connection |

Measured on GitHub's 4-CPU Linux runners:

| | Callbacks | Rill.Async |
|---|---:|---:|
| One read and one write without the kernel, x64 | 4 ns | about 135 ns |
| The same on Arm64 | 4 ns | about 225 ns |
| Heap per idle connection | about 160 B | about 655 B, or 945 B with an idle timeout |
| Server CPU, 16-byte echo over TCP | baseline | +4% x64, +6% to +8% Arm64 |
| Server CPU, Redis pipeline | baseline | +4% to +5% x64, +6% to +8% Arm64 |
| Server CPU, echo after thread pool work | baseline | +6% to +15% x64, none measurable on Arm64 |

System calls dominate a real request, so a large gap in the first rows becomes a small one over TCP. Most of the difference is the price of `await`, which a minimal adapter also pays. Callback servers never load this package or pay for its objects. The core gained a way to wake a connection, a handle that a class can store, and a cheaper read pause that callbacks benefit from too.

## Tradeoffs

- **Whatever a waiting handler holds stays in memory.** Rill keeps no input buffer for an idle connection. A buffer your handler allocates before the loop lives as long as the connection. Renting one after each read avoids that and costs a rent and a return per request.
- **Do not block.** Handlers run on a worker thread. Blocking one stalls every connection on that worker. Use `Task.Run` for slow synchronous work.
- **A stalled write stops reads.** A client that does not drain its replies cannot send more work, which bounds memory. Its cancel or close also goes unseen until it drains.
- **A handler busy with outside work does not see its client leave.** The next read or write reports the close. Pass a token with a timeout to bound the wait.
- **Nothing times out unless you pass a token.** A handler that waits without one can hold its connection open indefinitely.
- **Cancelling a pending write aborts the connection.** The client may already have part of the message. Cancelling a read loses nothing.
- **A cancellation that escapes the handler is not a fault.** The connection is aborted, but `Stats.Faults` does not change. Catch cancellations from your own dependencies, such as an `HttpClient` timeout, if you want to count them.
- **Outside work allocates.** `await` on a pending `Task` or thread pool completion costs a small allocation and two thread hops.
- **Use the connection only from its handler.** `ConfigureAwait(false)` in the handler leaves the connection, and touching it afterward throws. Libraries that use it internally are fine.
- **Await each operation once.** Completions are reused.

## Which one should I use?

Start with **Rill.Async** for request and response protocols, anything that calls a database or another service, and code a team has to maintain. Use **[callbacks](https://github.com/davidfowl/rill/blob/main/docs/protocol.md)** when every request is answered from memory, when you hold very large numbers of idle connections, or when you need precise control of each turn.

Read the [guide](https://github.com/davidfowl/rill/blob/main/docs/async.md), see [what it costs](https://github.com/davidfowl/rill/blob/main/docs/async-cost.md) or run the [sample](https://github.com/davidfowl/rill/blob/main/samples/Rill.Async/Program.cs).
