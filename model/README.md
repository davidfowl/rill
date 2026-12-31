# Checking the scheduler with TLA+

The [model](Rill.tla) asks what can happen between a timer leaving the deadline index and a connection being scheduled for its callback. Those operations take different locks. A thief can finish its turn, change a deadline or close a connection in between them. The connection owner must publish exactly once. An old notification must never give another worker concurrent access.

The [idle wake model](IdleWake.tla) checks three producers sharing an eventfd with one reader. Admissions, earlier timers and shutdown each publish work before claiming the signal. A second producer may join a pending wake. The reader drains the counter, clears the pending bit and checks the work before sleeping. With no timeout or unrelated I/O to rescue it, a sleeping reader with work must have a signal or a producer committed to delivering one. Moving the reset after the work check must violate `NoLostWake`. This is a bounded safety check. It assumes reliable eventfd operations and abstracts the work queue and memory ordering.

## Can the shared poller miss a wakeup?

[PairedPoll](PairedPoll.tla) models [two workers sharing epoll](../docs/paired-poll.md). Each worker can receive one socket edge and one external wake. A wake can race with the last timer check, the monitor wait or a syscall that has returned without publishing its batch. Only one worker can be the driver. The other worker must have a driver to wake it while parked. Under weak fairness of each worker's local steps, both edges and external wakes must eventually reach their owners.

Three negative controls omit the monitor signal for a sleeping owner, the wake flag between checking timers and electing a driver, or the notification when publishing a batch. No timeouts or unrelated I/O rescue a missed wake. The model assumes reliable eventfd operations and a serialized gate. It abstracts the queue as a set, omits descriptor reuse and does not bound service time. The [socket tests](../tests/Rill.Tests/PairedPollTests.cs) cover the concrete FIFO, generation tags, FIN and backpressure.

## Can another thread send on a connection safely?

[ConnectionOutput](ConnectionOutput.tla) models two senders, a completion and the worker sharing one socket through [the class of the same name](../src/Rill/ConnectionOutput.cs). A send can be partial or fail, the peer can disconnect at any time and one unrelated wake can arrive. At most one thread may write to the socket, nobody may use it after it is closed, each sender's messages stay in order after the handshake, and a graceful close comes after everything accepted has left. Output that is waiting must always have a thread that will come back for it, and every waiting sender must resume.

Five negative controls each break one rule. Two read the owner again after leaving the lock. The others close without waiting for a send, let go of the socket with bytes still queued, or let a send pass the handshake. The model has two messages per sender and a limit of one, and does not cover memory ordering or the C# itself. The [stress tests](../tests/Rill.Tests/OutputTests.cs) run the real class, but they catch only the last two of these five mistakes.

## Reproduce

Use Java 21 and the [TLA+ tools jar from v1.7.4](https://github.com/tlaplus/tlaplus/releases/download/v1.7.4/tla2tools.jar). The SHA-256 of the tested jar is `936a262061c914694dfd669a543be24573c45d5aa0ff20a8b96b23d01e050e88`.

```sh
TLA_JAR="$HOME/tools/tla2tools.jar" bash scripts/check-model.sh
```

The script runs TLC on [one-shot with stealing](Steal.cfg) and [persistent level readiness](Level.cfg). Logs and a deliberately incorrect copy of the specification are written under `artifacts/tlc`. Both configurations must pass, and the broken variant must violate `TimerSafety`. The script also checks the proposed [TX lifetime](TxLease.tla), the [receive handoff](InputLease.tla) and a separate negative control for each.

| Configuration | States generated | Distinct states | Depth | Safety and progress |
|---|---:|---:|---:|---|
| Steal | 6,184 | 1,057 | 22 | Passed |
| [Level](https://github.com/davidfowl/rill/actions/runs/52186673893/job/161376553001) | 3,402 | 629 | 18 | Passed |
| [Connection output](ConnectionOutput.tla) | 110,344 | 27,230 | 20 | Passed |
| TX lifetime | 24,040 | 4,547 | 21 | Passed |
| [Receive handoff](https://github.com/davidfowl/rill/actions/runs/52160850130/job/161293174521) | 17,257 | 2,895 | 13 | Safety passed |
| [WebSocket verification](https://github.com/davidfowl/rill/actions/runs/52198291170/job/161413908281) | 1,038 | 674 | 37 | Passed |
| [Pooled arrivals](DueArrival.tla) | 10,183 | 3,704 | 16 | Passed |
| [Receive batch](ReceiveBatch.tla) | 846 | 304 | 10 | Passed |

## When can a sleeping sender claim a group?

[DueArrival.tla](DueArrival.tla) models [pooled sender claims](../benchmarks/Rill.Benchmarks/ArrivalBatch.cs). Two senders observe the same cursor, wait and race to acquire groups of one to three arrivals. Five arrivals allow a short final group. A failed compare-and-exchange invalidates the earlier observation. The losing sender takes a fresh reservation and waits for its new deadline. Only the part of the reservation within the arrival limit counts.

`DueOnce` requires that each released arrival is due and that every reservation up to the cursor belongs to exactly one group, with no gaps. `Finishes` requires all five arrivals to be released and all attempts to end under weak fairness of the clock and aggregate sender actions.

The two negative controls accept a stale observation or release the group when only its first arrival is due. This model checks claim ownership. It leaves socket delivery, verification, and progress of individual senders to the TCP tests.

## When can the next update reuse a socket?

The [split client](../benchmarks/Rill.Benchmarks/SplitSender.cs) dispatches updates on one thread and checks replies on another. A new update changes the expected sequence and total on its socket. The verifier must finish checking that state before the writer uses the same socket again. The writer publishes complete FIFO slots, and the verifier releases one slot after each successful check. Both counters use release stores and acquire loads.

[SplitSender.tla](SplitSender.tla) visits four active sockets in cyclic order for nine updates. Each ring capacity from one to four is paired with every publication group that fits. `LiveSlots` checks the ring entries and the per-socket expected state, including the reply currently being verified. `Drains` requires all nine replies to be checked. The model assumes eventual replies, weak fairness and ordered publication. It abstracts the .NET memory model, deadlines, transport failures and shutdown.

The two negative controls in [check-model.sh](../scripts/check-model.sh) release a slot when verification begins and omit publication of the final short group respectively. TLC detects overwritten state in the first case and a deadlock in the second. [TCP tests](../tests/split.mjs) exercise the actual one-slot and full-cycle limits with a silent connection.

## The lost wakeup

```mermaid
sequenceDiagram
    participant H as Home loop
    participant Q as Home FIFO
    participant W as Thief
    H->>Q: Admit A, then B
    W->>Q: Claim A, leave B runnable
    W->>W: Set A's timer
    H->>H: Expire timer and release timer lock
    H->>Q: Notify A while thief owns it
    Note over Q,W: Record Repeat under the home lock
    W->>Q: Publish A to the tail, even if it wanted to wait
    Q->>H: Grant a later turn
    H->>H: Check the timer again before calling application code
```

The negative control deletes the transition from Owned to Repeat. TLC reaches a counterexample in seven states, including the initial state. After the two admissions, a thief takes the first slot, sets its timer and continues executing. The home loop expires the timer, then drops the notification. The timer is due and there is no hint, pending notification or repeat marker to bring it back. Enqueuing an owned slot immediately would instead risk two simultaneous owners.

## Relation to the code

The [read watch experiment](../docs/readwait.md) asks when a private worker can leave an existing read registration alone. `ReadRefinement` checks that every `KeepRead` step has the same state transition as publishing a wait. Adding the step leaves the reachable state count unchanged. Removing the guard on a pending timer hint violates `TimerSafety`. The model abstracts a burst of callbacks as one outstanding hint. The [TCP test](../tests/Rill.Tests/ProtocolTests.cs) exercises the actual eight-callback budget with a ninth due timer and no more input.

| Action | Runtime operation |
|---|---|
| Admit, Ready | [Publish a slot with a generation](../src/Rill/Connections.cs) and [enqueue once](../src/Rill/Scheduler.cs) |
| Take, Publish | Remove the FIFO head and publish an outcome under the home gate in Steal mode |
| ChangeTimer, Expire | Schedule, replace, cancel and remove from the [deadline index](../src/Rill/Timers.cs) |
| Notify | Validate the lifetime and revoke one-shot interest, or record a repeat when already owned |
| CheckTimer | [Check the current ready entry](../src/Rill/Transport.cs) at the start of a worker turn |

`Exclusive` checks owner multiplicity, queue multiplicity and registration state. `TimerSafety` checks that a due timer has a pending wake or a path to a worker. `QueueProgress` checks that queued work gets a turn. `TimerProgress` allows a due timer to be claimed, cancelled, replaced or removed by close. It does not promise a deadline or insist that every scheduled callback must fire.

The bounds are two slots, one distinguished timer, two lifetimes per slot, one home FIFO and at most one thief. The single timer represents one ID and only two deadline classes, future and due. FIFO, index and ownership changes represent atomic operations under the corresponding lock or a single owner. The model abstracts away the wheel geometry and deferred promotions. The [differential tests](../tests/Rill.Tests/WheelTests.cs) check those against ordered deadlines. Scheduling progress assumes callbacks eventually return, pending notifications and hints are processed, and a repeatedly enabled home dequeue eventually runs. Input, output, byte counts, the .NET memory model, actual kernel delivery, shutdown and generation wrap are outside this model. A passing model is evidence for the protocol under those assumptions. The native tests exercise the implementation separately.

## When can a transmit block be recycled?

[TxLease](TxLease.tla) models the ownership rule in the [zero-copy proposal](../docs/zero-copy.md). Two blocks can each be filled twice. Each reply takes one or two accepted portions. Ordinary sends take no kernel hold. A zero-copy send consumes a wrapping ID in a stream and holds the current block generation. Close discards the pending suffix, permits a second connection to occupy the slot and preserves outstanding holds. A release can resolve any subset of live tickets for one stream in any order.

`LeaseSafety` checks that neither a pending block nor a held block is free, that its generation remains unchanged while held and that live IDs are unique per stream. `RetiredReturns` checks eventual recycling under weak fairness of release and reclamation with finite work. The negative control sets `UnsafeReuse` to true. TLC finds four states consisting of initialization, fill, complete acceptance and recycling with an outstanding kernel reference.

This model assumes a trusted decoder supplies releases for the correct live tickets. It omits the native ABI, malformed or lost notifications, quarantine, packet delivery and unsafe aliases. It does not establish that a kernel or NIC avoided a copy. The proposal still needs tests for those boundaries.

## Who owns a partial frame?

[InputLease](InputLease.tla) checks a proposed receive optimization. A worker can parse a complete frame in its own scratch array. If a callback leaves unread bytes, the worker must give the array to the connection before publishing it. For example, the [bulk parser](../samples/Rill.Bulk/BulkProtocol.cs) can receive the first byte of a trailer on one worker and the second byte on another.

Two workers can take turns on either of two connections. Four buffers can move between the pool, workers and connections. A tag on each unread buffer records which stream wrote it. A turn can receive bytes, consume them, grow the buffer, publish the connection or drop it. `InputSafety` requires exclusive ownership and checks that each unread stream can still find its own data. The negative control leaves a published array on the worker. A single receive followed by publication suffices to break the invariant.

This is a bounded safety check. It assumes exclusive turns and an atomic publication boundary. It abstracts byte offsets, compaction, array sizes and native reads. The [fragmentation tests](../tests/Rill.Tests/BulkTests.cs) check parsing at byte boundaries.

## Can the owner reuse the poll buffer as the front of its queue?

[ReadyPrefix](ReadyPrefix.tla) checks a single owner against the original FIFO. Polls return up to three cookies in any order, including duplicates and a rejected generation. The owner can compact an empty queue's new arrivals in place. A later timer, admission or yield either coalesces with a queued slot or joins the linked tail. A poll cannot overwrite an unconsumed prefix.

TLC compares order, membership, uniqueness and depth after every transition. Under weak fairness for dequeue, each queued slot eventually gets a turn. A batch may mark one cookie for a terminal drain. The next turn must observe that request even if the slot is already queued or appeared earlier in the batch. The model retires that obligation at dequeue. The short-read experiment conservatively keeps the flag set for the rest of the connection.

Two negative controls serve a later linked slot first or discard a terminal flag on a duplicate. Each must violate equivalence to the reference FIFO. This model assumes atomic owner actions and a correct generation check. It abstracts timer payloads, callback duration, the OS and concurrent producers before their work reaches the owner. Socket tests exercise the actual TCP reads and half-close handling.

## When can completion storage be reused?

[Completion](Completion.tla) models one slot across two connection lifetimes. The [completion pool](../src/Rill/CompletionPoller.cs) has independent read and write cells. Each can be submitted twice in the model. A timer can start output while a receive is pending. Closing prevents new submissions and can race either direction's target packet with cancellation. A cancel acknowledgment can arrive even after slot reuse.

`CellSafety` compares the set of original packets owed by the kernel with the connection lifetime, direction and generation of every posted or canceling cell. The owner can reuse a cell after its target arrives and its result has been consumed or discarded. Both cells must retire before slot reuse. The two negative controls release a cell on a cancel acknowledgment or accept an old operation token. Either breaks the invariant.

`CloseDrains` checks that a closing lifetime eventually ends under weak fairness for cancellation, target delivery, owner cleanup and final close. This assumes that submitted operations settle, including after cancellation. The model abstracts exclusive turns, partial byte transfers, submission failures, generation wrap and the native ABI. Shutdown may close descriptors earlier and keeps storage pinned across the final drain. The [kernel tests](../tests/Rill.Tests/CompletionTests.cs) exercise that separate path.

## What if the kernel accepts only part of a receive batch?

[ReceiveBatch](ReceiveBatch.tla) isolates the interval between staging three reads on different sockets and settling them. The worker is the sole issuer. After shutdown joins the worker, the disposer can take over that role. A syscall can advance the kernel head by any prefix, including none, before returning. An interrupt retries from the observed head. A fatal error retracts the unconsumed suffix and retires just those reads locally. Target completions can race shutdown.

`Ownership` checks that each read is pending, kernel-owned or retired, that the sets are disjoint, and that no descriptor is closed while its read still needs submission. `Drains` assumes interruptions eventually allow progress and the kernel delivers owed targets. The three negative controls replay a prefix, retract an already consumed read or close before submission. All three violate ownership. The normal configuration visited 304 distinct states with TLC 2.19.

This bounded model assumes no SQPOLL thread and a trustworthy kernel head. It omits ring counter wrap, the memory model, the buffer layout and cancellation acknowledgments. The [synthetic submission tests](../tests/Rill.Tests/BatchTests.cs) exercise wrap and failure handling. The separate completion model covers cell reuse and cancellation.
