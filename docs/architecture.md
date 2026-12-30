# How Rill runs a connection

![Acceptor, worker event loop and connection slots](architecture.svg)

A TCP stream has one home worker for its lifetime. Native readiness or [I/O completions](completions.md), new admissions and connection timers meet in the worker's ready queue. Only the current owner can run a protocol callback. A worker can process many connections without keeping a thread or a task suspended for each one.

## Inspect a running server

Read `server.Stats` for totals and `server.Failure` for a fatal error. To locate a backlog, sample the event loops from a control thread. This also works while a protocol callback is blocked.

```csharp
for (int i = 0; i < server.WorkerCount; i++)
{
    WorkerStatistics w = server.GetWorkerStatistics(i);
    Console.WriteLine($"worker {i}  ready {w.Runnable}  pending I/O {w.OutstandingIo}  turns {w.Turns}");
}
```

* Compare **deltas** in turns, polls, events, repeat notifications, steals, would-blocks and bytes. A growing runnable queue with little progress on just one worker warrants a stack sample on that thread. Queue depth excludes admissions and the connection currently running.
* `OutstandingIo` counts operations still awaiting retirement on the home IOCP, [RIO completion queue](windows-rio.md) or ring. Idle receives count, so a large value can be normal. It is null on readiness backends. A connection can have a receive and send in progress together.
* Compare `NextTimerTimestamp` with `Stopwatch.GetTimestamp()`. A wheel wake can be a promotion. `long.MaxValue` means no scheduled wake. A single observation cannot measure a callback's actual lateness.

The [worker snapshot](../src/Rill/Scheduler.cs) reads existing fields without entering the scheduler, taking a queue lock or allocating a result object. Different fields and workers may be sampled at slightly different times. Formatting and exporting the sample are caller work. See the [allocation check](../benchmarks/results/monitoring/README.md) and [profiling guide](profiling.md).

### Find a blocked worker

A worker can be stuck with **zero runnable connections and zero faults**. In the [two-WebSocket reproduction](../benchmarks/results/monitoring/stall.txt), worker 0 stopped inside a timer callback. Its next timer was overdue. Linux showed 22 bytes waiting on the established socket, exactly one masked update. Worker 1 read 704 bytes and served 32 verified updates. When we released the callback, the timer fired and the client verified the pending reply.

Use three observations together when a client reports a stall.

1. Sample `GetWorkerStatistics` twice while requests are outstanding. Find a worker with no change in turns, events or bytes. Look for an overdue deadline. An idle worker can also show no progress.
2. On Linux, check `ss -tn state established '( sport = :8080 )'` with your listening port. A growing receive queue means data has reached TCP and the application has yet to read it. Check the protocol's pause state and pending writes, since backpressure can deliberately stop reads. A completion backend can already have moved data out of TCP.
3. For a JIT application, use `dotnet-stack report --process-id PID` and correlate thread names such as `Rill 0` with OS IDs from `ps -T -p PID -o tid,comm`. The report uses hexadecimal OS thread IDs. `ServerFault.ManagedThreadId` uses a different numbering system. Repeated samples inside a callback can identify a blocking operation. A single sample in a poll wait is normal. For Native AOT retain the matching symbols and use a native profiler or debugger.

To run the [fixture](../tests/Rill.Tests/WorkerStall.cs) on Linux with .NET 11, `ss` and `dotnet-stack` on PATH, use the commands below. The [script](../scripts/inspect-worker.sh) maps the blocked worker's OS ID to the captured stack and checks for the callback. It writes local diagnostics under `artifacts/`. Only the test process pauses a worker. Keep stack collection outside timed benchmarks.

```sh
dotnet build tests/Rill.Tests -c Release
bash scripts/inspect-worker.sh
```

Queue depth alone cannot attribute a slow update to one connection. For that, keep the connection ID and protocol progress in application state. To distinguish delayed dispatch at the sender from time after sending, compare [scheduled and send-to-reply latency](reply-stamps.md).

### Investigate a fault

`Stats.Faults` counts isolated exceptions. Set `CaptureFaults = true` in `Options` to keep the first one published while the sample slot is empty. Call `TakeFault()` from a monitoring thread to clear the slot and retrieve the original exception. The [sample consoles](../samples/README.md#inspect-a-running-sample) do this when you type `stats`.

```csharp
if (server.TakeFault() is { } fault)
{
    var age = System.Diagnostics.Stopwatch.GetElapsedTime(fault.Timestamp);
    Console.WriteLine($"{fault.Source} on thread {fault.ManagedThreadId}, {age.TotalMilliseconds:F1} ms ago");
    Console.WriteLine($"Connection {fault.ConnectionId}, exception type {fault.Exception.GetType().FullName}");
}
```

| Source | Connection ID | What to check |
|---|---|---|
| `StateFactory` | None | State creation failed on the acceptor before admission. |
| `Turn` | Slot and generation | Inspect the exception stack for a protocol callback, bound timer or I/O operation. The executing worker may have stolen the turn. |
| `Close` | Slot and generation | The close callback or adapter cleanup threw. The server continues releasing the connection. |
| `StandaloneTimer` | None | A callback registered with `server.ScheduleAt` threw. |

The ID matches `ConnectionContext.Id` during that connection's lifetime. Two readers racing to take a sample cannot receive the same one. Later faults still increment the counter while the slot is full. For example, a cleanup exception cannot overwrite a read exception that is still waiting there. With multiple workers, publication order can differ from throw order.

Capture is off by default. Enabling it retains the exception and its referenced objects until taken or the server is collected. Only exception handlers check the option. They never format or export the sample. Inspect the full exception in a trusted location because messages and stack traces can contain application data. The [worker allocation checks](../benchmarks/results/monitoring/README.md#fault-capture-on-successful-requests) cover successful requests with capture enabled in the samples.

Ordinary disconnects, protocol closes and socket errors returned as status codes do not pass through these exception handlers. Record the ID and protocol phase in application state if you need to investigate them. A fatal worker or listener failure remains in `server.Failure` even after a take. Running out of descriptors at accept, a refused interest change for one socket and a busy io_uring submission are no longer fatal. The [reliability study](reliability.md#what-broke) lists what the server now survives and how each case was tested.

## Follow one turn

```mermaid
stateDiagram-v2
    [*] --> Queued: accept and assign home
    Queued --> Owned: pop locally or steal
    Owned --> Owned: receive, parse or flush within budget
    Owned --> Queued: budget spent or Yield
    Owned --> Reading: waiting for input
    Owned --> Writing: send would block
    Owned --> Paused: PauseReads with no pending output
    Reading --> Queued: readable or timer
    Writing --> Queued: writable or timer
    Paused --> Queued: timer or wake
    Owned --> Closed: EOF, error, abort or final flush
    Closed --> [*]: cancel timers and release slot
```

1. The [acceptor](../src/Rill/Server.cs) accepts a native nonblocking socket, checks admission limits, assigns a home worker round robin and reserves a [slot](../src/Rill/Connections.cs). The worker can call `OnOpen` before the client transmits anything.
2. A [poller](../src/Rill/Poller.cs) delivers a slot index and generation. The [scheduler](../src/Rill/Scheduler.cs) validates both before using the slot by reference. A queued flag prevents duplicate insertion. A ready connection has one intrusive link in its home FIFO.
3. At the start of a [turn](../src/Rill/Transport.cs), the worker handles an initial open or claims expired timers. A pending output buffer takes priority over another read. Actual send and receive results determine progress.
4. `TProtocol.OnRead` receives the connection context, a reference to the slot's state and the unconsumed input span. Protocol code decides what to consume and whether to write or yield. The transport retains partial frames and unwritten output.
5. The worker publishes the next interest or requeues the connection when it reaches a budget. Only one owner is allowed to publish. After publication that worker must stop touching the slot.

A protocol `Close` does not release the slot at once. The worker shuts down sending, then discards input until the peer closes or `LingerMs` passes. `Stats.Active` includes connections in that wait.

On level-triggered epoll, a pause keeps the socket's read interest. If input arrives, the worker removes the interest without running a turn and adds it back when reads resume.

An explicit pause with no timer or pending write leaves the connection parked until server shutdown. Shutdown can reclaim slots from any state after all workers stop. It may call `OnClose` for an admitted connection that never got its first turn.

## What happens to partial input?

The span in `OnRead` is borrowed for one callback. Return without consuming an incomplete field and Rill waits for more bytes. After `Consume(n)`, Rill can present the remaining suffix in the same turn. An outstanding reply drains first. Store the parse phase and counters in `TState`.

The [bulk parser](../samples/Rill.Bulk/BulkProtocol.cs) processes up to 1 MiB a chunk at a time. It can finish a payload, leave a lone carriage return buffered, then verify the line feed on a later turn. The [slot](../src/Rill/Connections.cs) holds the array and cursors until every byte is consumed. If the buffer fills, the transport compacts it before growing it. An incomplete field that fills `MaxInputBytes` without progress closes the connection. The [handoff experiment](receive.md) measures the cost of delaying the assignment of the array to the slot.

## What is in a slot?

```text
Page (64 entries allocated together)
  Slot
    Transport       handle, generation, ownership flags, home worker,
                    input buffer and cursors, one pending output slice,
                    FIFO link and head of the connection timer list
    ProtocolState   TState stored in the same array element
```

A slot is stable while its connection lives. Its two fields are passed by reference. The runtime clears the entire entry on release, including managed references inside `TState`. An unused page can be released. An empty struct and alignment can still consume space. Arrays referenced by a struct are separate objects. Keep frequently accessed fields small and allocate large buffers only when needed.

The [generic protocol](../src/Rill/IProtocol.cs) has static callbacks and no per-connection protocol object. The JIT can specialize the service method for a pair of value types. The [compatibility adapters](../src/Rill/Compatibility.cs) store a reference to an object in the state field for applications written against earlier releases. Statistics and lifetime management are outside the per-frame callback path.

## A timer fires during a stolen turn

```mermaid
sequenceDiagram
    participant H as Home worker
    participant Q as Home FIFO
    participant W as Stealing worker
    W->>Q: Take a disarmed slot under the home lock
    W->>W: Run protocol with ref state
    H->>H: Expire deadline and mark timer ready
    H->>Q: Mark the owned slot for another turn
    W->>Q: Publish the finished turn under the same lock
    Q->>H: A worker acquires the next turn
    alt Timer still ready
        H->>H: Claim timer and remove registration
        H->>H: Run OnTimer
    else Previous owner cancelled or replaced it
        H->>H: Skip the stale notification
    end
```

The diagram shows the [connection deadline](protocol.md#timers-and-cancellation) path. Standalone callbacks are claimed when the event loop removes them from its heap. They bypass the connection queue. Either worker can claim the next turn. Under Steal, the timer lock protects both the [heap and hierarchical wheel](deadlines.md). With one owner, extending a distant wheel deadline can update the timestamp in place. The home worker isolates standalone callbacks in a separate heap in this configuration. The home queue lock protects ownership under Steal. Neither lock is held while application callbacks execute. If a timer expires while the socket is armed for one-shot I/O, the home worker first revokes that interest before allowing a steal. Linux Balanced uses persistent level-triggered interest and one owner. See [polling details](polling.md).

## Native boundary

The transport uses [P/Invoke](../src/Rill/Native.cs) for socket creation, configuration, I/O and close. The protocol can borrow a native handle to access OS features without adding a wrapper to every socket operation. The [inline tests](../tests/Rill.Tests/InlineTests.cs) read TCP_NODELAY through the OS while the protocol owns the connection. See the [handle lifetime and buffer rules](protocol.md).

The [client load generator](../benchmarks/Rill.Benchmarks/Peer.cs) uses the same native primitives for blocking client connections. A [test of assembly references](../tests/Rill.Tests/Tests.cs) checks that neither the runtime nor the native load generator links to managed networking assemblies. The [Kestrel comparison](../benchmarks/peers/Kestrel/Program.cs) runs as a separate executable. Only that project references ASP.NET Core and its socket transport.

The host process selects its GC mode before managed code starts. The example application opts into Server GC. The benchmark parent sets the mode only on .NET server children and [checks the actual mode](../benchmarks/Rill.Benchmarks/ServerRuntime.cs) before reporting a listening port.

The [zero-copy design](zero-copy.md) covers the buffer lifetime and ownership changes needed to send generated payloads directly from transport-owned pages. The [native comparison](native.md) covers the Windows RIO probe and the scheduling choices in Seastar and Tokio.

## From model to implementation

The [TLA+ specification](../model/README.md) isolates the ownership and timer race above. The home worker can release the timer lock before acquiring the queue lock. A stolen turn can end in that interval. The model exercises both orders, including cancellation, slot reuse and stale notifications. A deliberate mutation checks whether the model detects a lost wakeup.

The [send path](../src/Rill/SharedPayload.cs) stores one reference and two integers in the pending write. The reference selects an array, a memory manager or a Linux file handle. The integers track the unsent range. Short writes advance this cursor. A worker that takes over the next turn sees the remaining range under the same ownership rule as protocol state. The scheduler charges actual bytes in both directions regardless of the representation.
