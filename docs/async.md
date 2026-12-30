# Async handlers

`Rill.Async` hides the callback model. You write one async method per connection. The layer is an ordinary `IProtocol<TState>` that uses only Rill's public API.

```csharp
using var server = new AsyncServer(Echo, new Options { Port = 8080 });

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

## Tradeoffs

Rill chose these. Each has a cost.

| Choice | What it buys | What it costs |
|---|---|---|
| Handlers run on the worker thread | No thread hop for socket work. No locks for connection state | Blocking code stalls every connection on that worker |
| Reads stop while a write is stalled | Bounded memory per connection. Ordered replies. One kernel interest per socket | A peer's cancel or close is not seen until it drains. If both sides only send, both can stall |
| Reads happen only when the handler asks | A slow handler slows its own client | A handler waiting on outside work does not see the peer leave |
| Input is borrowed until the next await | No copy | Copy what you need to keep |
| Output is borrowed until `WriteAsync` completes | No copy | The buffer cannot be reused earlier |
| Timeouts and cancellation use `CancellationToken` | Standard .NET code. Tokens combine with shutdown and flow into library calls | Memory for each token, and only waits that receive it are covered |
| Completions are reused | Reads and writes allocate nothing | Await each `ValueTask` once, and only from the handler |

Reading and writing can both be pending, so a handler can push data while it waits for input. Only a stalled write holds reads back.

## How callbacks map to awaits

| Protocol | Async handler |
|---|---|
| `OnOpen` | The handler starts |
| `OnRead` with a borrowed span | `await c.ReadAsync()` returns true, then read `c.Input` |
| Return without consuming | Call `ReadAsync` again. It waits for more bytes |
| `Write`, then `OnWritable` | `await c.WriteAsync(buffer)` |
| `PauseReads` and `ResumeReads` | Automatic. Rill reads only while the handler has a read pending |
| `OnTimer` | `await c.DelayAsync(...)`, or a `CancellationTokenSource` with `CancelAfter` |
| `GetWaker` and `OnWake` | `await` anything else, such as `Task.Delay` or a database call |
| `OnClose` | `ReadAsync` returns false, `WriteAsync` throws `ConnectionClosedException`, `c.Closed` is cancelled |
| `Close` | Return from the handler |
| A thrown callback | A thrown handler. It counts as a fault and closes that connection |

## Rules

- Handler code runs in the connection's turns, one piece at a time. Its own state needs no locks. State shared between connections does.
- **Do not block.** The handler runs on the worker thread, so blocking stalls every connection there. Use `Task.Run` for slow synchronous work.
- `c.Input` is valid until the next await. The compiler stops you from keeping the span across one. Consume bytes before awaiting anything else.
- The buffer passed to `WriteAsync` is borrowed, not copied. Leave it unchanged until the await completes. Writes above `MaxResponseBytes` are sent in chunks.
- `ConfigureAwait(false)` in the handler leaves the connection. Using the connection from there, or awaiting one of its pending operations, throws `InvalidOperationException`. Libraries that use it internally are fine.
- One read, one write and one delay can be pending at a time. Await each `ValueTask` once.
- A handler waiting on something other than the socket does not read, so it does not notice that the peer has left until its next read or write.
- Nothing times out by default. Pass a `CancellationToken` to each wait it should cover, including outside work.
- Cancelling a read or a delay throws `OperationCanceledException` and leaves the connection usable. No input is lost.
- Cancelling a pending write aborts the connection, because the peer may already have part of it. If the token was cancelled before the call, nothing is sent and the connection stays open.
- An `OperationCanceledException` that escapes the handler aborts the connection without counting a fault. This includes cancellations from your own dependencies, so catch those if you want them counted.
- After the connection closes there are no more turns. If the handler is still waiting on other work, the rest of it runs on the thread pool. An exception thrown there reaches `TaskScheduler.UnobservedTaskException`, not `Stats.Faults`.

## What it costs

Measured on GitHub's 4-CPU Linux runners at revisions `7ba3791` and `9bc5ac7`, with two workers. Each cell gives the median change in server CPU per operation for the two runs. An identical callback build moved by up to 3% (one 6% outlier), so treat smaller differences as noise.

| Workload | Async against callbacks, x64 | Arm64 |
|---|---:|---:|
| 16-byte echo | +9%, +3% | +8%, +7% |
| Redis, 16 commands per batch | +4%, +4% | +8%, +9% |
| HTTP, 128 KB bodies | +3%, -3% | +3%, +1% |
| Echo after reusable thread pool work | +9%, +14% | +17%, +23% |
| Echo after `Task.Run` | +9%, +3% | +17%, +18% |

With tokens, the connection handle and the cheaper pause, two later runs at `2cb9e85` and `d39f462` measured:

| Workload | x64 | Arm64 |
|---|---:|---:|
| 16-byte echo | +4%, +4% | +8%, +6% |
| Redis, 16 commands per batch | +5%, +4% | +6%, +8% |
| HTTP, 128 KB bodies | +2%, -2% | +1%, +1% |
| Echo after reusable thread pool work | +6%, +15% | 0%, 0% |

The last row is noisy. Single rounds on x64 ranged from -13% to +26%.

### Part of the pattern

A minimal adapter with none of the layer's safety shows what `await` itself costs. Without the kernel, one read and one write take:

| | x64 | Arm64 | Heap per idle connection |
|---|---:|---:|---:|
| Callbacks | 3-4 ns | 4 ns | 159 B |
| Minimal adapter | 73-102 ns | 141-148 ns | 432 B |
| `Rill.Async` | 105-140 ns | 197-203 ns | 895 B |

- Suspending and resuming a handler takes 37-47 ns on x64 and 64-70 ns on Arm64. An echo does it twice.
- Reads and writes allocate nothing. The echo ran no collections in either model.
- `await` on outside work allocates. The runtime creates a 64-byte delegate to post a reusable completion, or a 48-byte continuation for a `Task`. At 100,000 waits a second that was about two to four gen 0 collections a second and 0.5-1.5 ms of pause.
- Outside work crosses threads twice in either model. The echo made two system calls per request. With thread pool work it made about eight, mostly `futex` and `epoll_ctl`.

Building with .NET 11 runtime-async was slower here. The echo handler took 127-208 ns on x64 and 269-271 ns on Arm64, because every await really suspends.

### Part of this layer

The tables above were measured before revision `dc174ac` removed objects from the layer. It detects a finished handler at the end of each turn instead of wrapping it in another async method, completes reads and writes without synchronization, and creates a queue only when a second continuation is waiting. On the same machines:

| | x64 before | x64 after | Arm64 before | Arm64 after |
|---|---:|---:|---:|---:|
| Heap per idle connection | 897 B | 617 B | 895 B | 615 B |
| One read and one write, no kernel | 150 ns | 145 ns | 200 ns | 172 ns |
| Server CPU, 16-byte echo | | -0.1% | | -1.6% |
| Server CPU, Redis | | +0.4% | | -1.8% |

The memory saving is clear. The CPU changes are within noise on x64 and close to it on Arm64. The cost is more code here, and awaiting a pending operation from another thread throws.

### Cancellation

At `2cb9e85`, against the same layer at `28dc7cb` with its old `SetDeadline`, a connection timer. "Token" passes one that never fires. "Timeout" also calls `CancelAfter` for every request. CPU is the change against `SetDeadline`. The same build varied by up to 3%.

| | `SetDeadline` | No token | Token | Timeout |
|---|---:|---:|---:|---:|
| Server CPU, 16-byte echo, x64 | | -6% | -4% | 0% |
| Server CPU, 16-byte echo, Arm64 | | -5% | -4% | 0% |
| Server CPU, Redis, x64 | | -1% | -1% | +2% |
| Server CPU, Redis, Arm64 | | -5% | -6% | 0% |
| Heap per idle connection | 617 B | 655 B | 850 B | 945 B |

A standard idle timeout costs the same CPU as the connection timer it replaced. The price is about 330 B for each connection that uses one, mostly the `CancellationTokenSource`, its registration and its timer.

### A handle instead of a pointer

The layer used to keep a raw pointer to the callback's `ConnectionContext`. It now stores a [`ConnectionHandle`](protocol.md#use-a-connection-from-a-class), which looks the connection up again on each use. No code in the layer is `unsafe`. Against the pointer at `03c0547`:

| | x64 | Arm64 |
|---|---:|---:|
| One read and one write, no kernel | 122 to 136 ns | 188 to 225 ns |
| Server CPU, 16-byte echo | +0.4% | +0.5% |
| Server CPU, Redis | +0.8% | -2% |
| Heap per idle connection | +31 B | +32 B |

The CPU changes over TCP are within noise.

### Part of the core

- **`OnWake`** is the one feature the pattern needed. Existing callback protocols did not get measurably slower.
- **`GetHandle` and `InputMemory`** let the layer drop unsafe code. Callbacks that do not call them run no new code, and the connection slot did not grow.
- **Pausing reads** used to cost two `epoll_ctl` calls per outside wait in either model. Now Rill leaves level-triggered interest in place and removes it only if input arrives during the pause. The other pollers did not change.

Change in callback CPU per request from the cheaper pause, at `2e1265e`. The async handlers changed by similar amounts.

| Client | x64 | Arm64 | `epoll_ctl` per request |
|---|---:|---:|---:|
| One request at a time, thread pool work | -13% | -15% | |
| One request at a time, 1 ms delay | -14% | -13% | 2 to 0 |
| Two outstanding, thread pool work | -8% | -6% | 1 to 0.13 |
| Two outstanding, 1 ms delay | +1% | +1% | 1 to 1 |

In the last row input arrives during every pause. That is the worst case, and the change is within noise. The third row varied widely between rounds on x64. The table above this section was measured with the old pause in both models.

## Does `IValueTaskSource` help?

It removes allocation. It does not measurably change server CPU for socket reads and writes. These are minimal echo adapters that differ only in what the handler awaits:

| Awaited | x64 | Arm64 | Allocated per echo | Server CPU against `Task` |
|---|---:|---:|---:|---:|
| A new `Task` for each operation | 123 ns | 240 ns | 192 B | |
| Reused `ManualResetValueTaskSourceCore` | 94 ns | 158 ns | 0 | 0%, -1% |
| Reused source written for turns | 82 ns | 109 ns | 0 | -1%, -5% |

`Rill.Async` uses the third form. It needs no synchronization because one thread at a time awaits and completes. By itself it did not measurably change server CPU. It also lets the layer see that a handler is waiting on its own operation, which is what makes the wrapper method unnecessary.

It matters more for outside work. This changes only what completes the wait:

| Awaited | Allocated per request | CPU against `Task.Run`, x64 | Arm64 |
|---|---:|---:|---:|
| `Task.Run` | 109 B | | |
| `ManualResetValueTaskSourceCore` | 52 B | -5%, -7% | -7%, -3% |
| Source that posts one cached delegate | under 1 B | -8% | -4% |

A library that completes work for these handlers can avoid the allocation the way [`PoolSource`](../benchmarks/Rill.Benchmarks/AsyncFloor.cs) does. No core or layer change is needed.

## Compare the models

The benchmark server hosts the same HTTP, Redis and WebSocket parsers under either model. `RILL_API=async` and `async-timed` pair with `inline` and `inline-timed`.

```sh
RILL_API=async-timed node tests/interop.mjs
RILL_API=async-timed dotnet benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll bench 1 2 3 2 all Balanced
```

`scripts/async-cost.sh <part>` runs the comparison. The **Async handler cost** workflow runs every part and prints its records in the job logs.
