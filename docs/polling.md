# What a readiness event means for the scheduler

Rill accepts TCP connections on one thread. Each worker owns one poller and one queue. A ready event gives a worker a reason to try nonblocking I/O. Only the result of `recv` or `send` tells it how much progress it made. A single turn can consume several frames, part of one frame, or no bytes at all.

See [Linux call costs and readiness batching](kernel.md) for a burst test and two controls that reduce repeated level-triggered notifications.

The [private epoll experiment](edge-prefix.md) gives level and edge triggering the same ready queue. It isolates the extra read needed to reach would-block and checks what happens when the last packet carries FIN.

How many sockets are ready together also depends on when Linux runs the worker. The [wakeup experiment](wake-policy.md) varies the Linux scheduling policy while keeping Rill’s polling policy fixed.

Each listener and worker [owns its event storage](wait-storage.md). A returned count bounds the records decoded on that wait. An earlier, larger batch can leave valid-looking cookies in the rest of the span.

Every `stackalloc` has a compile-time length. A worker reserves 64 tags and passes only `tags[..config.PollBatch]` to the poller. A smaller batch reduces the kernel return limit while the stack reservation stays fixed. The listener asks for one event.

The design question is **who remembers unfinished work when a worker yields?** The choice determines the syscall cost, the number of speculative reads and whether another worker can safely take the connection.

| Mode in the Linux experiment | When the worker can sleep | Cost or failure to guard against |
|---|---|---|
| Level-triggered, one owner | After a complete reply with no buffered input, or after would-block. The kernel reports a still-ready descriptor again. | Duplicate ready entries, including notifications while a connection is already on the runnable queue. Keep one queued bit and one FIFO link per slot. |
| Edge-triggered, one owner | After would-block. When the budget runs out first, put the connection on the local FIFO immediately. | Returning to the wait after a partial drain may strand data. A speculative read after a short exchange can cost another syscall. |
| One-shot, explicit rearm | After publishing the next interest with `EPOLL_CTL_MOD`. A runnable slot can move between workers while disarmed. | Rearming on every exchange costs syscalls. Rearming before finishing all slot mutations creates a race with the next owner. |

Rill uses level-triggered epoll for Linux Balanced by default. Steal and the other policies retain one-shot registrations on connected sockets. The Linux listener always has a single owner and uses level readiness. Balanced allows up to 64 input handler calls per turn, up to 256 KiB of reads plus writes at low depth, 64 KiB at depth eight or above, and checks for new readiness every eight turns or on an empty queue. The byte limits assume the default quantum. [Measured results and reproduction](benchmarks.md).

## When to poll again

On Linux, a large level-triggered batch can report the same socket several times before the socket reaches the front of the queue. Rill suppresses duplicate queue entries. Receiving and checking each duplicate still costs CPU. For workloads with many ready sockets and short turns, try the following setting.

```csharp
var options = new Options
{
    Workers = 4,
    Policy = Scheduling.Balanced,
    FinishReadyBatch = true
};
```

After a poll returns *n* events, the worker allows up to `Math.Max(8, n)` turns before checking for new readiness again. A batch holds at most 64 events. The queue stays FIFO. A turn can yield, block on output or need more input. The interval gives the queue more time to advance without requiring a complete frame or response from every socket. An empty queue polls immediately. Timer and admission checks still occur between turns.

With this hint, an `IProtocol` worker that finds an empty queue can [keep the front of the FIFO in its tag buffer](ready-prefix.md). It discards stale generations and coalesces duplicate notifications. Later admissions and continuations join the linked tail. A timer for an already queued slot marks it in place. The owner consumes the prefix before reusing the buffer or taking from the tail. Stealable queues always use links.

The default remains eight turns. A longer interval can delay discovery of a new socket event while other work runs, especially with large writes or expensive callbacks. The hint applies only to Balanced level-triggered epoll. Windows, macOS and one-shot or edge-triggered pollers keep their existing intervals. See the [scheduler experiment](dispatch.md) and [96-socket test](../tests/Rill.Tests/Tests.cs).

## Behaviors checked against other implementations

### A partial read can use up the only edge

[Go 1.24](https://github.com/golang/go/blob/go1.24.0/src/runtime/netpoll_epoll.go#L49-L54) registers read, write and peer shutdown with edge triggering. [Mio 1.0.3](https://github.com/tokio-rs/mio/blob/v1.0.3/src/sys/unix/selector/epoll.rs#L114-L124) also uses edges and selects interests per registration. Rill's edge experiment uses one direction at a time. Copying only the flag into a loop that returns to sleep after a reply would lose the guarantee of progress.

The Linux [epoll manual on starvation](https://github.com/mkerrisk/man-pages/blob/man-pages-5.13/man7/epoll.7#L548-L563) recommends a user-space ready list when fully draining a descriptor would starve others. Our [worker](../src/Rill/Scheduler.cs) leaves unfinished work runnable on budget exhaustion. The edge variant continues reading until would-block, maintaining that invariant across turns. The [native test](../tests/Rill.Tests/Tests.cs) reads one byte of a reply and immediately polls again without another send. Only the level-triggered registration repeats in this test. A one-shot rearm recovers the remaining input. Further edges are possible when more data arrives.

### Write readiness can keep an idle worker busy

[Redis 7.4.2](https://github.com/redis/redis/blob/7.4.2/src/ae_epoll.c#L57-L85) updates registrations as its requested interests change. An idle connected TCP socket usually has room in its send buffer. Watching it permanently for level-triggered writes can cause the wait to return on every call.

Rill attempts to write first. Balanced retains an unsent suffix and watches writes only if the send would block. A budget yield stays local. Once output clears and the worker can wait for input, it restores read interest. While there is a pending reply the application cannot produce another, bounding application output per connection. The probe verifies repeated write readiness on an idle socket and checks it stops after switching back to reads. A separate slow-reader test fills a send queue, serves a second connection on the same worker, then verifies all twelve 1 MiB replies.

### A descriptor number can already refer to a new client

[nginx 1.26.3](https://github.com/nginx/nginx/blob/release-1.26.3/src/event/modules/ngx_epoll_module.c#L837-L919) checks an instance bit against the live connection and checks again before processing writes. [Go](https://github.com/golang/go/blob/go1.24.0/src/runtime/netpoll_epoll.go#L165-L172) validates a sequence embedded in the event. [The .NET 10 socket engine](https://github.com/dotnet/runtime/blob/v10.0.0/src/libraries/System.Net.Sockets/src/System/Net/Sockets/SocketAsyncEngine.Unix.cs#L373-L376) describes a different approach where a reused context can retry a false notification.

Rill puts a 32-bit generation and a 32-bit slot index in the kernel's 64-bit user data. The queue receives only validated indices. Zero denotes the listener and all ones denotes a wakeup. The generation skips zero on wrap. This protects against stale notifications within a generation cycle. Ownership and the one-shot rule still matter. A tag does not synchronize concurrent access to the same live connection. Tests inject stale tags after slot reuse in both a retained page and a reclaimed page, then round-trip a high-bit cookie through the native poller. These are deterministic checks, separate from live connection churn.

### FIN may accompany the last request

[Netty 4.1.118](https://github.com/netty/netty/blob/netty-4.1.118.Final/transport-classes-epoll/src/main/java/io/netty/channel/epoll/EpollEventLoop.java#L475-L509) handles incoming data before acting on peer shutdown. Its outbound-first step also covers outbound connection attempts. [libuv 1.50](https://github.com/libuv/libuv/blob/v1.50.0/src/unix/linux.c#L1532-L1555) handles a bare error or hangup by prompting the requested I/O operation. [Redis](https://github.com/redis/redis/blob/7.4.2/src/ae_epoll.c#L99-L106) maps error and hangup to both directions.

Rill handles already connected streams. It completes any pending reply, consumes buffered frames and uses a zero-byte receive to recognize orderly EOF. A hard error can still prevent delivery. The regression client sends two requests, calls `shutdown(SHUT_WR)`, checks both responses and then expects closure. This was run for every policy and all three Balanced pollers on Linux.

### Waking a sleeping worker is a separate scheduling operation

On Linux, shutdown sets the stop flag before signalling the acceptor and each worker. The server joins every thread that can issue a wake before closing the first poller. The ordinary idle wait is capped at one second and shortened to the next timer, with a two-millisecond cap for stealing. IOCP and io_uring workers use the same deadline and stealing caps. The Windows acceptor still uses WSAPoll. The [wake model](../model/IdleWake.tla) checks the order of draining the counter, clearing the pending bit and inspecting work.

[Go](https://github.com/golang/go/blob/go1.24.0/src/runtime/netpoll_epoll.go#L68-L88) coalesces eventfd writes. Its [poll loop](https://github.com/golang/go/blob/go1.24.0/src/runtime/netpoll_epoll.go#L140-L155) avoids consuming a wake in a nonblocking poll that might race with a sleeping poller. Rill has exactly one consumer per poller. It can drain that counter on either kind of wait and check deadlines before sleeping again. An external insertion that advances the earliest deadline signals the worker. Later deadlines need no wake. Cancellation can cause a harmless early return. A wake counts as no connection work.

[nginx's timer tree](https://github.com/nginx/nginx/blob/release-1.26.3/src/event/ngx_event_timer.c#L17-L27) allows duplicate deadlines and finds the minimum. Rill uses an [indexed binary heap](../src/Rill/Timers.cs) of reusable entries per worker, ordered by timestamp and insertion sequence. Heap operations take O(log n) apart from occasional capacity growth. A [connection-bound timer](protocol.md) also scans the small set of IDs attached to one connection. Reading the next deadline is O(1). Linux uses `epoll_pwait2` for fractional-millisecond waits, falling back to rounded-up `epoll_wait` if the symbol or syscall is unavailable or the host denies it. The loop rechecks the clock before dispatch.

The [.NET Unix engine](https://github.com/dotnet/runtime/blob/v10.0.0/src/libraries/System.Net.Sockets/src/System/Net/Sockets/SocketAsyncEngine.Unix.cs#L322-L328) limits continuous event processing to give other work time. Rill limits due timers to 16 callbacks per loop pass. Tests keep a zero-delay callback continuously runnable while serving traffic. These limits cannot preempt a blocking application callback.

## What transfers to other kernels

| System | Important difference | Status in Rill |
|---|---|---|
| [libuv on kqueue](https://github.com/libuv/libuv/blob/v1.50.0/src/unix/kqueue.c#L353-L394) | Read and write filters are separate. EOF can appear on a read event. A user filter can wake the poller. | The macOS path uses EV_ONESHOT per direction, a cookie in udata and EVFILT_USER for wakeups. The [Darwin measurements](native-pollers.md#macos) compare change lists and immediate waits. |
| [libuv on IOCP](https://github.com/libuv/libuv/blob/v1.50.0/src/win/core.c#L465-L497) and [Go on Windows](https://github.com/golang/go/blob/go1.24.0/src/runtime/netpoll_windows.go#L170-L177) | IOCP delivers completed operations in batches. Each outstanding operation needs a stable context and buffer until completion, even when closing. A timer wake can go to a different waiting thread. | The current Windows path uses WSAPoll, which scans descriptors. A wake can interrupt the empty-set wait. With sockets present Rill requests at most 2 ms. The [measured wake](native-pollers.md#windows) took about 15 ms on a Windows runner. The IOCP control measured signaling only. |
| [liburing poll](https://github.com/axboe/liburing/blob/liburing-2.8/man/io_uring_prep_poll_add.3#L30-L48) | A multishot poll may yield many completions. The MORE bit determines whether the request persists. | The experimental Linux ring uses single-shot POLL_ADD with tagged user data. Actual reads and writes are still native recv and send. Only synthetic queue layout and wraparound were tested because this host denies ring setup. |

When `IProtocol` timers make an armed one-shot socket runnable, the home loop revokes its pending interest before publishing the connection. If a thief already owns the connection, expiry marks it for another turn under the home queue lock. The executing worker finishes its current callback before publishing that turn. [IOCP and io_uring](completions.md) follow separate ownership rules. An outstanding transfer may complete during a timer turn. Its packet belongs to one operation and the bytes stay in a pinned cell until consumed or discarded.

The source links describe design choices. The measurements compare implementations inside Rill. They do not benchmark those external systems against one another.
