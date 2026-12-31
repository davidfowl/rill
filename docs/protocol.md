# Writing a protocol

Start a server with `new Server<TProtocol, TState>(options)`. The protocol is a struct implementing `IProtocol<TState>` with static callbacks. Each connection gets a separate `default(TState)` stored in its slot. Struct constructors and field initializers do not run. Initialize resources in `OnOpen` and release them in `OnClose`. A worker receives the admission notification even if the peer has sent nothing. See the [line echo server](../samples/Rill.Echo/Program.cs).

To supply server-specific data, pass `createState: () => new MyState(sharedData)` to the constructor. The optional factory runs once per admission on the acceptor. Keep it short. A factory exception closes that socket, increments `Stats.Faults` and skips callbacks. The [heartbeat benchmark](../benchmarks/Rill.Benchmarks/BoundTimersLab.cs) uses it to share a measurement array across connections for one server. Only the slot itself has exclusive ownership. Synchronize concurrent mutations of shared data separately.

## Callback order

| Callback | When it runs | Useful actions |
|---|---|---|
| `OnOpen(ref ConnectionContext c, ref TState state)` | First worker turn, before any input | Send a greeting or arm an idle deadline |
| `OnRead(ref ConnectionContext c, ref TState state, ReadOnlySpan<byte> input)` | Unconsumed input is available and previous output is complete | Parse one or more frames, consume bytes, write or pause |
| `OnWritable(ref ConnectionContext c, ref TState state)` | A complete application write drained into the kernel and the connection is still open | Reuse the previous buffer or submit the next chunk |
| `OnTimer(ref ConnectionContext c, ref TState state, int timerId)` | The deadline is due and the connection has a turn | Expire a session, resume reads, or send when writable |
| `OnWake(ref ConnectionContext c, ref TState state)` | Another thread called `Wake()` on this connection's waker | Pick up a result produced elsewhere |
| `OnClose(ref ConnectionContext c, ref TState state)` | Terminal cleanup, after timer cancellation | Release application-owned state |

Only `OnRead` is required. The other callbacks have empty default implementations. Calls on one connection are serialized. Calls on different connections can run in parallel. Stealing permits the executing thread to change between turns. Application code must never block waiting for another callback on the same connection. A thrown callback increments `Stats.Faults` and closes just that connection. Enable [fault capture](architecture.md#investigate-a-fault) to inspect an isolated exception and its connection ID. Check `Server.Failure` for fatal errors affecting a worker or listener.

## Buffers and backpressure

Whoever allocates a buffer owns it. The other side borrows it for a set time, and nothing is copied to extend that time.

| Data | Owner | Borrowed by | Until |
|---|---|---|---|
| The `OnRead` input | Rill | Your callback | The callback returns |
| A buffer passed to `Write` | You | Rill | `OnWritable` or `OnClose` |
| A `SharedPayload` | You | Every connection sending it | `OnWritable` or `OnClose` on each. Dispose it after the last one |
| `TState` | The connection | The worker running its turn | The callback returns |

Nothing checks that an output buffer stays unchanged. A mistake there sends the wrong bytes.

The context is a borrowed `readonly ref struct`. Both references are valid only during the callback. Keep mutable state in `TState`. The lifetime ID combines a generation and slot index. It is useful for logging. It is scoped to the server and can eventually wrap.

- `Consume(n)` advances through the current input. Several calls accumulate. An invalid count is a handler error. Returning without progress asks for more input. A full incomplete frame at `MaxInputBytes` closes the session. Retained input can be presented again.
- `Write(ReadOnlyMemory<byte>)` submits one nonempty buffer up to `MaxResponseBytes`. Keep that memory unchanged until the next `OnWritable` or `OnClose`. The application can submit a slice of a precomputed response. Rill retains the unwritten suffix across partial sends. A completed send only means the kernel accepted the bytes.
- `Write(byte[] buffer, int offset, int count)` borrows an [array range](write-range.md) with the same limits and lifetime. For example, the [echo sample](../samples/Rill.Echo/Program.cs) can reuse a large array and call `c.Write(state.Reply, 0, length)` for just the current line. Do not modify the range or return the array to a pool while it is pending.
- A read callback that responds should consume the corresponding input. One pending write suspends additional read callbacks. Timers can still run. `CanWrite`, `PendingBytes` and `TryWrite` allow a timer to skip or coalesce a push under backpressure. A second `Write` while busy throws. Empty or oversized buffers throw even with `TryWrite`.
- `PauseReads()` stops input processing and can leave bytes buffered. Arrange a timer or a write completion that calls `ResumeReads()`. With no pending output or timers a paused connection can remain idle until shutdown, even if the peer has disconnected. `ReadsPaused` reports the explicit pause flag.
- `Yield()` ends this turn and requeues the connection. A callback that repeatedly yields without progress can keep a worker busy.
- `Close()` flushes pending output and then closes gracefully, without another write callback. The server shuts down sending so the peer sees the end of the stream at once. It then discards any further input until the peer closes its side or `LingerMs` passes. Connection timers are cancelled and no callback but `OnClose` runs during that wait. Closing at once with unread input would make the OS send a reset that can [destroy the reply](reliability.md#closing-with-input-unread). `Abort()` drops unsent application output and closes immediately. Neither can retract bytes already accepted by the OS.

### Results from another thread

A context cannot leave its callback. `c.GetWaker()` returns a small handle that can. Store it, finish work on any thread, publish the result somewhere thread-safe and call `waker.Wake()`. The connection then gets an `OnWake` turn on its worker. Several wakes can share one callback, and a callback can run with nothing new to do, so check the published state each time. Waking a closed connection does nothing, even if its slot has been reused. **On Windows a wake is slow by default.** Another thread can't interrupt `WSAPoll`, so an otherwise idle worker notices a wake after about 14 ms. With `UseIocp` it takes microseconds. [Rill.Async](async.md) uses this to resume an `await`.

### Send from another thread

`c.Write` works only in a callback. To send from any thread, create a `ConnectionOutput` in `OnOpen` and forward three callbacks to it:

```csharp
struct State { public ConnectionOutput Output; }

public static void OnOpen(ref ConnectionContext c, ref State s) => s.Output = c.CreateOutput();
public static void OnWake(ref ConnectionContext c, ref State s) => s.Output.Flush(ref c);
public static void OnWritable(ref ConnectionContext c, ref State s) => s.Output.Flush(ref c);
public static void OnClose(ref ConnectionContext c, ref State s) => s.Output?.Close();

// Anywhere, from as many threads as you like:
if (!await output.SendAsync(bytes)) return; // The connection has closed.
```

It behaves like a `PipeWriter` that several threads can share. The bytes are copied and always accepted. The result completes at once, unless more than `maxPendingBytes` are waiting. Then it completes when half of that is left. `Complete()` closes once everything has left, and `Abort()` drops the connection.

If nothing else is waiting, the bytes go to the socket on the thread that sent them. Otherwise they join what is waiting and leave in one write. Pass `more: true` when you will send again soon, and the worker does the write instead, which gives the next send time to join.

- **It costs a copy and a lock for each send.** A callback that can use `c.Write` with its own buffer does neither. A connection without an output pays nothing.
- **Await the result.** A sender that ignores it can queue without limit.
- **Use `c.Write` only before the first `Flush`,** for example for a handshake. Mixing them later can interleave bytes.
- **`OnClose` waits for a send in progress on another thread.** That is one system call that cannot block.
- **Bytes sent on the caller's thread are not in `Stats.WrittenBytes`.** Completion backends always send on the worker.

### Use a connection from a class

A context is a `ref struct`, so the compiler keeps it on the stack. A class that runs inside your callbacks can store `c.GetHandle()` instead and call `handle.GetContext()` when it needs the connection. `c.InputMemory` is the current input in a form a class can store. [Rill.Async](async.md) is built on both. Prefer the context where you can use it.

- **The compiler no longer checks the lifetime.** Each `GetContext()` looks up the slot and throws `ObjectDisposedException` if that connection has ended, even if its slot has been reused.
- **Nothing checks the thread.** Use the handle only on the thread running one of this connection's callbacks. Anywhere else it races with the worker. Use a waker from other threads.
- **A handle allows what its callback allowed.** Only one made in `OnRead` can consume input, so get a new one in each callback.
- **Do not read `InputMemory` after the callback returns.** Rill reuses that memory, and later it can hold another connection's bytes.

### When a field is incomplete

The [streaming RESP parser](../samples/Rill.Bulk/BulkProtocol.cs) shows two ways to make progress. For a short field such as a split `\r\n`, return without consuming it. Rill retains those bytes and tries to read more. For a large body, process the available part, call `Consume(n)` and store the remaining count in `TState`. Never keep the input span across callbacks.

After you consume bytes, Rill can call `OnRead` again with the buffered suffix before the socket receives another byte. That suffix could be the trailer or even the next request. The [walkthrough](../samples/README.md#streaming-resp) traces both cases. Size `MaxInputBytes` for the longest prefix you need to retain.

## Native socket access

`c.DangerousGetSocketHandle()` borrows the Unix file descriptor or Windows `SOCKET` as a native-sized integer. A protocol can pass it to a platform-specific function such as `getsockopt` for the duration of the callback. See the [live TCP_NODELAY probe](../tests/Rill.Tests/InlineTests.cs).

Rill owns the descriptor, blocking mode and poll registration. Never retain, close, transfer or re-register the handle. Avoid direct reads and writes. They bypass buffered input, pending output, I/O budgets and statistics, and can reorder bytes. The OS may reuse the same number immediately after close.

## Timers and cancellation

Choose the owner of the work. A worker can sample counters or refill a shared quota even when there are no connections. A connection can expire a session or send a heartbeat while holding exclusive access to its state. Both use one-shot deadlines on the event loop, in monotonic `Stopwatch` timestamp units. A deadline makes work eligible. A busy worker can run it late.

| Owner | Arm | Cancel | Last point cancellation can win |
|---|---|---|---|
| Worker | `server.ScheduleAt(timestamp, callback, worker)` | `token.Cancel()` from any thread | Before the worker removes the callback from the heap |
| Connection | `c.ScheduleAt(timestamp, id)` or `c.ScheduleAfter(delay, id)` | `c.CancelTimer(id)` during a connection callback | Before the worker claims that ID for `OnTimer`, even if expiry has queued a turn |

### Worker callbacks

```csharp
long due = Stopwatch.GetTimestamp() + Stopwatch.Frequency;
TimerToken token = server.ScheduleAt(due, SampleCounters, worker: 0);
// From a control thread, if the sample is no longer needed
bool prevented = token.Cancel();
```

The worker defaults to zero. Passing timestamp zero makes the callback immediately eligible. The callback can run before the caller receives the token. Keep it short. It runs on the selected thread and has no ownership of any connection. It can outlive a connection, so never retain a context or rely on worker affinity to access a slot. The [allocation probe](../benchmarks/Rill.Benchmarks/AllocationLab.cs) uses immediate callbacks to read each worker’s own allocation counter.

`TimerToken` is a copyable value identifying one registration. All copies refer to the same deadline. A successful cancellation prevents invocation. A false result can mean the token was empty, cancelled, claimed, or invalidated by shutdown. **It does not mean the callback has finished.** A stale copy cannot cancel a new occupant of the same timer slot. For an external resource that must outlive a callback, arrange a completion signal or wait for server disposal on a control thread.

### Connection deadlines

```csharp
c.ScheduleAfter(TimeSpan.FromSeconds(10), timerId: 1);
c.ScheduleAt(Stopwatch.GetTimestamp() + Stopwatch.Frequency, timerId: 2);
bool cancelled = c.CancelTimer(1);
```

IDs are local to the connection. Setting the same ID replaces the previous deadline. Cancellation by ID targets the **current** registration. After a refresh, cancelling that ID removes the new deadline. Each deadline fires at most once. Use an absolute `Stopwatch` deadline for periodic work if you need to avoid drift. Decide whether missed periods should be skipped or caught up.

Every connection carries a single integer link to its timers. With k IDs on a connection and n deadlines on a worker, the default indexed min-heap costs O(k + log n) for replacement or cancellation. Storage grows and is reused. Bound the number of timer IDs in application code.

Set `new Options { ConnectionTimers = TimerIndex.HierarchicalWheel }` to try the [hierarchical wheel](deadlines.md) for idle deadlines. Extending a distant deadline can leave its bucket unchanged. This takes O(1) for the head ID, O(k) to find another ID. The wheel uses an exact heap for near deadlines. A large cohort can incur work when the original bucket opens even if few timers fire. Standalone worker callbacks always use a heap.

Expiry marks an entry ready and queues its connection. A worker claims it immediately before invoking `OnTimer`. Cancellation or replacement can still win between expiry and dispatch. Ready timers on one connection are claimed by deadline and then insertion order. Closing suppresses further timer callbacks and rejects new deadlines. Cleanup removes all remaining deadlines before `OnClose`. A reused slot has a different generation. The worker examines up to 16 expirations and 64 wheel promotions per pass and up to eight timer callbacks per connection turn before trying I/O. These limits cannot preempt application code. The [heartbeat workload](../benchmarks/Rill.Benchmarks/BoundTimersLab.cs) shows server push from a timer and rearming on write completion.

### What cancellation stops

Cancelling a timer only prevents that invocation. It cannot interrupt a callback, retract a send, or cancel an external operation. An idle timer that should disconnect a peer must explicitly call `c.Abort()` or `c.Close()`. If you need a deadline on a slow write, keep the connection open while it drains. Arm the deadline when submitting the write, cancel it in `OnWritable`, and abort on timeout. Calling `Close()` immediately would suppress the timeout.

Rill has no public cross-thread command to cancel a connection timer by connection ID. A standalone callback on the home worker cannot substitute for a serialized connection turn, especially with stealing. For an external cancellation signal today, protocol code can check a shared flag in its next callback. Changing the flag alone will not wake an idle connection.

See the [worker handoff diagram](architecture.md#a-timer-fires-during-a-stolen-turn). The [dispatch tests](../tests/Rill.Tests/TimerTests.cs) cover the standalone cancellation race. The [heap](../tests/Rill.Tests/ProtocolTests.cs) and [wheel](../tests/Rill.Tests/WheelTests.cs) tests cancel or replace due entries before the connection claims them.

## Lifecycle and transport limits

[Options](../src/Rill/Server.cs) sets the per-server policy. The constructor validates it before starting workers. A connection can stream more than either buffer limit by consuming input incrementally and chaining writes from `OnWritable`.

| Setting | Default | What it controls |
|---|---|---|
| `Workers` | Processor count capped at 8 | 1–128 worker threads, plus a separate acceptor |
| `MaxConnections` | 8,192 | Live sessions across workers. At capacity, new sockets are closed and counted in `Rejected`. On Linux and macOS the effective limit is lower when the process descriptor limit could not hold this many with 32 to spare. |
| `LingerMs` | 1,000 | Longest wait for the peer to close after `Close()`, 0 to 60,000 ms. Zero closes at once. |
| `KeepAliveSeconds` | 0 (off) | TCP keepalive idle time, up to 86,400 s. The OS probes every third of that and drops the connection after three unanswered probes. Without it or a protocol timer, a peer that [vanishes silently](reliability.md#connections-whose-peer-vanished) holds its slot. |
| `MaxInputBytes` | 64 KiB | Unconsumed bytes per connection, 1 byte to 64 MiB |
| `MaxResponseBytes` | 4 MiB | Bytes per write, any positive `int` |
| `Quantum` | 64 KiB | Base read and write budget per turn, 1 KiB to 16 MiB. Balanced and Adaptive scale it with queue depth. Drain ignores this byte budget. |

Several independent constants happen to be 64. [Admissions per pass](../src/Rill/Scheduler.cs) bound how long new connections can delay established ones. [Events per poll](../src/Rill/Server.cs) bound stack space. [Slots per page](../src/Rill/Connections.cs) and [buckets per wheel level](../src/Rill/TimingWheel.cs) each correspond to the bits of a separate 64-bit bitmap. Changing one does not require changing the others.

Dispose the server from a control thread. Shutdown stops admission, joins the workers, discards pending output and timers and closes all remaining sessions. Cleanup may run on the disposing thread after workers stop. A connection admitted just before shutdown can receive cleanup before its first worker turn. Do not assume an established protocol state in cleanup.

The [completion backends](completions.md) work with the generic server and the compatibility facade. Select `UseIocp` on Windows or `UseIoUring` on Linux. [`UseRio`](windows-rio.md) is an experimental third choice on Windows x64 with Balanced scheduling. Select one backend at a time. Timers may write while a receive remains outstanding. Cancellation starts only on final close or shutdown. A slot cannot be reused until its target completions have retired. RIO cancels by closing the socket. Once canceled, `DangerousGetSocketHandle()` throws `ObjectDisposedException` even during `OnClose`.

## Compatibility

`Server.StartProtocol(factory, options)` adapts the original object-based `IProtocol`. Its factory runs on the acceptor and must return a fresh object per connection. The adapter calls `IDisposable.Dispose` after `OnClose` if implemented. Inline state has no implicit disposal.

`ISession.Receive(ReadOnlySpan<byte> input)` returns a `Reply` value. Return `Reply.More` for incomplete input, `Reply.Abort` to disconnect, or `new Reply(consumed, output, close)`. Keep the reply stable until the next call or disposal. This path uses the same bounded I/O and scheduler. It does not offer connection-bound callbacks.

## Sending one snapshot to many connections

For a frequently reused immutable object, prepare a `SharedPayload` off the event loop. It copies the source **once**. Pass a reference through your state factory and call `c.WriteShared(state.Payload, offset, count)` where you would use `Write`. The range must be nonempty, within the snapshot and no larger than `MaxResponseBytes`. The same backpressure, turn budget and completion rules apply. Each connection has its own offset, including after a short send.

Keep the payload undisposed until **every** borrowing connection has received `OnWritable` or `OnClose`. A simple lifetime is to create the payload first and dispose the server before disposing the payload. Treat early disposal as a programming error. It can interrupt outstanding sends.

Linux uses an anonymous memory file and `sendfile` when available. `UsesSendFile` tells you which representation was selected. Other platforms, missing kernel support and permission denial with EPERM use one owned array. Resource exhaustion still throws. A later send failure follows the normal transport error path. Account for the file descriptor and kernel pages in addition to process RSS. Keep ordinary `Write` for per-request data. See the [HTTP workload](../benchmarks/Rill.Benchmarks/InlineProtocols.cs) and [measurements](profiling.md).
