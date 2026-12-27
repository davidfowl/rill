# Zero-copy TCP in Rill

**Design proposal.** Keep the current copy path for small frames and the Linux file path for reusable content. The first experiment should send **large, dynamically generated replies** directly from bounded transport-owned memory with Linux `MSG_ZEROCOPY`. Preserve the protocol callbacks and Balanced scheduler. Measure page retention and the latency of nearby interactive traffic before making a default change.

A zero-copy claim needs a boundary. For transmit, the target is to generate payload bytes once and let the NIC read those pages without a CPU copy into a kernel socket buffer. For receive, the target is to parse payload bytes directly where the NIC placed them. TCP headers, framing, checksums, DMA, encryption and completion handling still cost time. A pinned array, registered region or successful syscall alone establishes neither result.

## What Rill does today

| Path | Data movement | When the application can reuse memory |
|---|---|---|
| `OnRead` | Native `recv` fills connection storage. The parser borrows a span. Buffer maintenance may move a partial frame. | The input span expires at callback return. `Consume` advances a cursor. |
| `Write` | [PendingWrite](../src/Rill/SharedPayload.cs) keeps a reference, offset and length. [Native.Write](../src/Rill/Native.cs) borrows the pointer for the syscall. Ordinary TCP copies into kernel storage. | [OnWritable or OnClose](protocol.md) ends the borrow, including after a short write or abort. |
| `WriteShared` | [SharedPayload](../src/Rill/SharedPayload.cs) copies once into a private Linux `memfd` off the loop. `sendfile` can reference file pages for many sends. Other platforms and selected creation failures use one owned array. | The constructor snapshots its input immediately. Keep the payload alive and undisposed through the last outstanding write. |

Each `sendfile` call supplies an independent file offset. [Transport](../src/Rill/Transport.cs) charges actual progress and retains the suffix across turns. The private descriptor is created with close-on-exec, without file seals. Its contents never change through this API. The [Linux sendfile contract](https://man7.org/linux/man-pages/man2/sendfile.2.html) requires shared file contents to remain unchanged until the reader consumes them. Closing the private handle after the final send drops a reference. Rewriting that file for the next response would violate the contract. Constructing a fresh snapshot per reply also restores a payload copy.

The [four-trial loopback comparison](../benchmarks/results/paths/summary.md) illustrates why the byte budget belongs in the experiment. These are existing Linux medians for a 1 MiB HTTP object. The last column comes from a separate mixed run with eight downloads and 1,000 small requests per second.

| Rill path | Gbit/s | Server CPU µs/download | Download p99 ms | Mixed scheduled probe p99 ms |
|---|---:|---:|---:|---:|
| Ordinary, 64 KiB quantum | 51.65 | 321.244 | 3.026 | 6.426 |
| Shared, 64 KiB | 68.61 | 242.651 | 1.990 | 3.832 |
| Ordinary, 512 KiB | 73.03 | 226.946 | 2.832 | 15.777 |

The [syscall profile](../benchmarks/results/profile/syscalls.csv) confirms 48,656 `sendfile` calls in the shared HTTP trace. Neither the trace nor loopback throughput establishes what a NIC did. No results here measure the proposed dynamic path.

## The lifetime that changes

Track three distinct events. **Acceptance** advances the TCP stream cursor. **Release** allows the storage to be overwritten. **Delivery** requires separate evidence from the peer. The first two can be far apart. A kernel fallback copy can release memory before packets leave the host.

Passing `MSG_ZEROCOPY` inside today's `Write` would let an application overwrite bytes still in flight after `OnWritable` or `OnClose`. Instead, extend [ConnectionContext](../src/Rill/IProtocol.cs) with one optional operation. Sketch only, using a static generic fill method to avoid allocating a delegate per write.

```csharp
public interface IOutputWriter<TState> where TState : struct
{
    static abstract int Fill(ref TState state, scoped Span<byte> destination);
}

// Proposed member of ConnectionContext
public bool TryWriteGenerated<TWriter, TState>(ref TState state, int capacity)
    where TWriter : struct, IOutputWriter<TState>
    where TState : struct;
```

* Reserve the pending slot and an exclusive page-aligned block before calling `Fill`. Check `MaxResponseBytes`. Return false without calling the writer when busy, closing or out of blocks. The caller can use ordinary `TryWrite` or retry on a bounded timer. Pool exhaustion alone creates no `OnWritable` callback. Avoid a spin on `Yield`.
* Publish only a successful return of `1..capacity` initialized bytes. Unwind the reservation on exceptions or invalid counts. Forbid retaining pointers or reentering the connection while filling. A scoped span limits safe C# escapes. A copied token alone would leave writable aliases. Treat unsafe producers as trusted code.
* Apply ordinary pending-output and timer rules. Use the same filled block for copying if the kernel or policy declines zero copy. Fire `OnWritable` once on final acceptance if still open. Ownership of the block stays with Rill throughout.

```mermaid
flowchart LR
    A[Free block] --> B[Fill exclusively]
    B --> C[Pending bytes]
    C -->|Short send| C
    C -->|Accepted or discarded| D[No pending bytes]
    D -->|All kernel holds released| A
    D -->|Release evidence lost| E[Quarantine]
```

Maintain a per-worker array of records only for participating connections. A block tracks its generation, pending range and outstanding holds. An operation records the block generation and exact range, plus an identity independent of the connection slot. Reserve a record **before** submitting. An asynchronous submission counts as a hold from publication. Recycle only when the writer has returned, the pending range is empty and all holds are gone.

Suppose a 64 KiB reply gets 48 KiB accepted on ticket 7 and 16 KiB on ticket 8. A release for 8 can arrive first. Ticket 7 still protects the block. If the second call used ordinary `send`, only 7 needs a notification. An abort before the second call drops the 16 KiB suffix and still owes 7.

## First experiment on Linux epoll

Use [Linux's documented MSG_ZEROCOPY contract](https://github.com/torvalds/linux/blob/v6.15/Documentation/networking/msg_zerocopy.rst). Start with Balanced, level-triggered, one owner per socket. Keep ordinary sockets on their existing path.

1. Set `SO_ZEROCOPY` before first use. Own the socket's entire zero-copy send sequence and error queue. Forbid competing sends with that flag and external error-queue consumers through `DangerousGetSocketHandle`. On unsupported hosts select copying. Linux suggests roughly 10 KB as a starting crossover. Decide per **actual send range** after applying the turn budget.
2. Submit with `MSG_ZEROCOPY | MSG_NOSIGNAL`. Only positive sends consume a per-socket unsigned 32-bit ID starting at zero. Attach exactly the accepted prefix to that ID. Retry `EINTR`, arm writes on `EAGAIN` and on `ENOBUFS` try copying the unsent bytes within budget. Preserve all earlier holds.
3. [Epoll.Wait](../src/Rill/Poller.cs) currently returns tags alone. Preserve `EPOLLERR` for participating sockets and retain error interest even with reads paused and no pending write. Drain `recvmsg(MSG_ERRQUEUE | MSG_DONTWAIT)` to would-block or a completion budget. [epoll reports errors unconditionally](https://man7.org/linux/man-pages/man2/epoll_ctl.2.html). A notification alone must never close a connection. Handle real socket errors and hangups separately.
4. Validate ancillary lengths, alignment, level and type, including `SOL_IP/IP_RECVERR` for IPv4. Require `ee_errno == 0` and `ee_origin == SO_EE_ORIGIN_ZEROCOPY`. Resolve the inclusive modular range `[ee_info, ee_data]` against known live IDs. Expect coalescing, wrap and out-of-order delivery. Bound the distance from oldest outstanding to next ID below 2³¹, even with a persistent hole. Validate a range before walking it. Release each ticket once.
5. Count `SO_EE_CODE_ZEROCOPY_COPIED` separately. Coalescing limits the precision of per-byte attribution. Repeated copying should disable new attempts on that route. Scatter-gather support, checksumming and intervening devices matter. Linux TCP loopback forces deferred copies, including paths through local packet capture. Test across machines without a local packet sniffer.

### Fairness, close and pressure

Use bounded batches of tickets as well as the existing byte and timer budgets. A single range can describe many completions. Store its remaining cursor and requeue maintenance locally on budget exhaustion. Interleave it with the ready FIFO and timers. Keep the poller and release table on the home worker. Disable this fast path with stealing until completion ownership and handoff have a model. No additional thread or stack per connection is needed.

Cap outstanding blocks, tickets, detached descriptors and held pages per connection and per worker. Charge full blocks, including partially used tails. For example, 64 blocks of 256 KiB on each of two workers cap payload storage at 32 MiB. Allocating 1 MiB per 4,096 clients would consume 4 GiB. At 25 Gbit/s a mean hold of 1 ms already implies 3.125 MB of payload in flight. Size for measured hold times, fragmentation and slow peers. Include locked memory limits, socket buffers and metadata separately. Fall back to copying before a slow peer consumes the whole pool.

[Server cleanup](../src/Rill/Server.cs) currently releases connection slots on close. Split logical close from release tracking. Flush on `Close`, discard unsent bytes on `Abort`, cancel timers and invoke `OnClose` exactly once. Hand outstanding Linux tickets and the descriptor to a bounded drain record, initiate write shutdown and keep reading the error queue. Use a separate poll identity. A stale connection event cannot run protocol code. A late release still has to reach its original block. On server stop, drain before tearing down pollers or transfer ownership to shutdown cleanup.

A timeout, successful cancellation request, descriptor close or truncated control message (`MSG_CTRUNC`) provides no release proof. On lost or inconsistent evidence, stop new submissions, close the affected socket and quarantine unresolved blocks without returning them to the allocator. Charge quarantined pages against a process-wide limit through server restarts in that process. Expose a fault and disable the path when depleted. This intentionally sacrifices bounded capacity to prevent corruption.

## Other native paths

**Linux io_uring.** [PollRing](../src/Rill/PollRing.cs) submits `POLL_ADD`, discards completion flags and treats negative results as failures. [Protocol timers require synchronous disarm](polling.md). A data path needs a separate operation dispatcher and a model for asynchronous cancellation.

* Probe `IORING_OP_SEND_ZC` and supported flags. Put a unique operation token in `user_data`. Allow one unresolved send result per stream to preserve ordering on short sends. Budget completion space for two entries per operation plus cancellation and other work.
* The [first CQE](https://github.com/axboe/liburing/blob/master/man/io_uring_prep_send_zc.3) gives send progress or an error. If `IORING_CQE_F_MORE` is set, retain memory until `IORING_CQE_F_NOTIF` even on failure. Without `MORE`, that operation has no further notification. A cancel CQE belongs to the cancel operation. Drain original results and promised notifications.
* Decode notification flags before interpreting `res`. With `IORING_SEND_ZC_REPORT_USAGE`, check the unsigned [IORING_NOTIF_USAGE_ZC_COPIED bit](https://github.com/torvalds/linux/blob/v6.15/include/uapi/linux/io_uring.h). Registration for fixed buffers can amortize pinning while consuming locked memory between requests. Keep registration alive through all references.

**Windows.** The [RIO probe](../benchmarks/Rill.Benchmarks/WindowsRioLab.cs) uses a registered client and the normal Rill server. A server experiment would use registered sockets, a request queue per socket and a serialized completion queue per worker. [RIORegisterBuffer](https://learn.microsoft.com/en-us/windows/win32/api/mswsock/nc-mswsock-lpfn_rioregisterbuffer) locks pages. [RIOSend](https://learn.microsoft.com/en-us/windows/win32/api/mswsock/nc-mswsock-lpfn_riosend) reserves the **entire registration** until completion, even for a slice. Register TX blocks independently. Keep [receive storage](https://learn.microsoft.com/en-us/windows/win32/api/mswsock/nc-mswsock-lpfn_rioreceive) separate. [RIONotify](https://learn.microsoft.com/en-us/windows/win32/api/mswsock/nc-mswsock-lpfn_rionotify) wakes IOCP for a queue. [RIODequeueCompletion](https://learn.microsoft.com/en-us/windows/win32/api/mswsock/nc-mswsock-lpfn_riodequeuecompletion) supplies per-request status, identity and bytes. Drain and rearm, then deregister only after all requests finish. Compare against ordinary overlapped IOCP at equal concurrency. Registration alone gives no end-to-end DMA guarantee.

**macOS.** Retain kqueue and ordinary writes for generated replies. Prototype [Darwin sendfile](https://github.com/apple-oss-distributions/xnu/blob/main/bsd/man/man2/sendfile.2) for immutable files. Its input fd comes first and the length pointer reports progress even alongside `EAGAIN` or `EINTR`. Advance that prefix before rearming or retrying. Keep potentially blocking file preparation off worker threads.

## Receiving and encryption

Provided buffers and multishot ordinary receive can reduce allocation or submission work while preserving a kernel copy. Evaluate actual receive copy avoidance independently.

* [TCP_ZEROCOPY_RECEIVE](https://github.com/torvalds/linux/blob/v6.15/tools/testing/selftests/net/tcp_mmap.c) maps eligible page-aligned payload into a reserved window. Handle copied tails and `recv_skip_hint` via normal reads in stream order. Measure how often packet layout permits mapping.
* [io_uring ZC Rx](https://github.com/torvalds/linux/blob/v6.15/Documentation/networking/iou-zcrx.rst) requires NIC header/data split, queue steering and RSS isolation. Use a registered area, multishot `RECV_ZC` and extended completion offsets. Return each range once through the refill ring after the last user releases it. Keep unconsumed protocol bytes valid across turns. Copy a small partial frame into existing input storage to avoid stranding a whole receive page. A future forwarding path must hold the input until dependent TX releases too. Bound that dependency to preserve receive capacity.
* User-space TLS transforms plaintext into ciphertext. Measure those bytes separately. [Linux TLS_TX_ZEROCOPY_RO](https://github.com/torvalds/linux/blob/v6.15/Documentation/networking/tls.rst) applies to read-only `sendfile` with device offload. Keep source bytes immutable through retransmissions. Test encrypted traffic separately from cleartext.

## Validation gates

1. The [bounded TX lifetime model](../model/README.md#when-can-a-transmit-block-be-recycled) checks two blocks, two generations, wrapping IDs, partial accepts, copied suffixes, out-of-order releases and slot reuse. Its negative control catches recycling on acceptance. Next, model the range decoder and missing notifications with bounded quarantine. Compose timer expiry and cancellation with the scheduler's ownership transitions.
2. Drive a deterministic fake completion source through wrap, duplicate and truncated messages, reordered ranges, negative CQEs with `MORE`, queue saturation, timer aborts, worker shutdown and descriptor reuse. Poison recycled pages and verify payload sequence and content at the receiver. Require zero unexplained holds at teardown.
3. On two physical hosts compare ordinary writes, shared files for reusable content, generated copies and generated zero-copy sends with identical generation work. Sweep 4 KiB to 1 MiB, queue depths, RTT, loss and slow readers. Include repeated HTTP downloads with scheduled small probes, pipelined cache traffic and long-lived stateful WebSockets with idle deadlines. Keep scheduler, worker count, Server GC, affinity and byte budgets fixed per comparison. Run randomized repeated trials and a prolonged churn soak.
4. Report verified goodput, server CPU per delivered byte, p99/p99.9 scheduled latency, timer lateness, fallback counts, release-delay histograms and peak held pages. Record NIC offloads, retransmits, kernel CPU and softirq distribution, faults, RSS, locked memory, GC, worker stacks and context switches. Correlate [OS and runtime profiles](profiling.md) with completion counters. Keep intrusive tracing separate from timed runs. Enable a path only where CPU savings repeat at target throughput within predeclared latency and memory limits.
