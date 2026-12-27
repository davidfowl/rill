# Writing a protocol

Start a server with `Server.StartProtocol(factory, options)`. The factory runs on the acceptor and must return a fresh object. Keep construction short. The worker receives an admission notification even if the client has sent nothing. That makes server greetings and timeouts on completely silent peers possible.

## Callback order

| Callback | When it runs | Useful actions |
|---|---|---|
| `OnOpen(ref ConnectionContext c)` | First worker turn, before any input | Send a greeting or arm an idle deadline |
| `OnRead(ref ConnectionContext c, ReadOnlySpan<byte> input)` | Unconsumed input is available and previous output is complete | Parse one or more frames, consume bytes, write or pause |
| `OnWritable(ref ConnectionContext c)` | A complete application write drained into the kernel and the connection is still open | Reuse the previous buffer or submit the next chunk |
| `OnTimer(ref ConnectionContext c, int timerId)` | The deadline is due and the connection has a turn | Expire a session, resume reads, or send when writable |
| `OnClose(ref ConnectionContext c)` | Terminal cleanup, before optional `IDisposable.Dispose` | Release application-owned state |

Only `OnRead` is required. The other callbacks have empty default implementations. Calls on one connection are serialized. Calls on different connections can run in parallel. Stealing permits the executing thread to change between turns. Application code must never block waiting for another callback on the same connection. A thrown callback increments `Stats.Faults` and closes just that connection. Check `Server.Failure` for fatal errors affecting a worker or listener.

## Buffers and backpressure

The context is a borrowed `readonly ref struct`. Keep connection state in the protocol instance. The lifetime ID combines a generation and slot index. It is useful for logging. It is scoped to the server and can eventually wrap.

- `Consume(n)` advances through the current input. Several calls accumulate. An invalid count is a handler error. Returning without progress asks for more input. A full incomplete frame at `MaxInputBytes` closes the session. Retained input can be presented again.
- `Write(ReadOnlyMemory<byte>)` submits one nonempty buffer up to `MaxResponseBytes`. Keep that memory unchanged until the next `OnWritable` or `OnClose`. The application can submit a slice of a precomputed response. Rill retains the unwritten suffix across partial sends. A completed send only means the kernel accepted the bytes.
- A read callback that responds should consume the corresponding input. One pending write suspends additional read callbacks. Timers can still run. `CanWrite`, `PendingBytes` and `TryWrite` allow a timer to skip or coalesce a push under backpressure. A second `Write` while busy throws. Empty or oversized buffers throw even with `TryWrite`.
- `PauseReads()` stops input processing and can leave bytes buffered. Arrange a timer or a write completion that calls `ResumeReads()`. With no pending output or timers a paused connection can remain idle until shutdown, even if the peer has disconnected. `ReadsPaused` reports the explicit pause flag.
- `Yield()` ends this turn and requeues the connection. A callback that repeatedly yields without progress can keep a worker busy.
- `Close()` flushes pending output and closes without another write callback. `Abort()` drops unsent application output. Neither can retract bytes already accepted by the OS.

## Connection deadlines

```csharp
c.ScheduleAfter(TimeSpan.FromSeconds(10), timerId: 1);
c.ScheduleAt(Stopwatch.GetTimestamp() + Stopwatch.Frequency, timerId: 2);
bool cancelled = c.CancelTimer(1);
```

IDs are local to the connection. Setting the same ID replaces the previous deadline. Both methods schedule one callback. Use an absolute `Stopwatch` deadline for periodic work if you need to avoid drift. Decide whether missed periods should be skipped or caught up.

The home worker maintains an indexed min-heap of struct entries. Every connection carries a single integer link to its timers. For k timers on a connection and n on the worker, replacement and cancellation cost O(k + log n). This targets a few timers per client. Heap capacity grows and is reused. Bound the number of timer IDs in application code.

Expiry marks an entry ready and queues its connection. A worker claims it immediately before invoking `OnTimer`. Cancellation or replacement can still win between expiry and dispatch. Ready timers on one connection are claimed by deadline and then insertion order. Close removes all pending deadlines. A reused slot has a different generation. The worker examines up to 16 heap expirations per pass and up to eight timer callbacks per connection turn before trying I/O. These limits cannot preempt application code. The [heartbeat workload](../benchmarks/Rill.Benchmarks/BoundTimersLab.cs) shows server push from a timer and rearming on write completion.

`Server.ScheduleAt(long timestamp, Action callback, int worker = 0)` remains available for standalone worker timers. Its `TimerToken.Cancel()` is safe from other threads. These callbacks have no connection ownership and can outlive a connection.

## Lifecycle and transport limits

Dispose the server from a control thread. Shutdown stops admission, joins the workers, discards pending output and timers and closes all remaining sessions. Cleanup may run on the disposing thread after workers stop. A connection admitted just before shutdown can receive cleanup before its first worker turn. Do not assume an established protocol state in cleanup.

The public scheduling options work with both APIs on the normal platform pollers. The experimental io_uring poller currently lacks synchronous revocation of a pending poll. `StartProtocol` rejects `UseIoUring` to avoid double dispatch when a timer needs to take control of an armed connection.

## Existing request/response API

`ISession.Receive(ReadOnlySpan<byte> input)` returns a `Reply` value. Return `Reply.More` for incomplete input, `Reply.Abort` to disconnect, or `new Reply(consumed, output, close)`. Keep the reply stable until the next call or disposal. This path uses the same bounded I/O and scheduler. It does not offer connection-bound callbacks.
