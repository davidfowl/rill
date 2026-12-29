# What happens when the OS misbehaves?

[Fuzz run](https://github.com/davidfowl/rill/actions/runs/52567222247) at [65bc0e8](https://github.com/davidfowl/rill/commit/65bc0e85871f777bc175c835cc51a5d3a9fc2e1e) · Records for [Linux x64](../benchmarks/results/chaos/linux-x64.txt), [Linux Arm64](../benchmarks/results/chaos/linux-arm64.txt), [macOS](../benchmarks/results/chaos/macos.txt) and [Windows](../benchmarks/results/chaos/windows.txt) · [Harness](../tests/Rill.Tests/ChaosTests.cs) · [Workflow](../.github/workflows/chaos.yml)

**Randomized clients and injected system call failures found five ways to stop the whole server, one way to leak connections and one way to destroy a reply. All seven are fixed and every poller now passes.** The clean runs came after the fixes. Several limits remain and are listed at the end.

## What ran

The server runs a small verification protocol in a child process. Clients in the parent process fragment and pipeline frames, ask for replies of up to 2 MiB and read them slowly, set timers, pause reads, half-close, reset, leave in the middle of a frame, send bytes the server will never read before it closes, send oversized lengths and trigger deliberate exceptions. Every reply is checked byte for byte. Each run ends with a ledger from the server:

* no fatal error and the process still serves a fresh connection
* exactly one isolated fault per deliberate exception
* every open matched by a close and no live connection once all clients are gone
* no operation outstanding and no descriptor leaked after disposal

| Host | Pollers | Runs | Connections | Bytes checked |
|---|---|---:|---:|---:|
| Linux x64 | epoll level, edge and one-shot, io_uring with and without batched receives, six scheduling policies | 63 | 1,298,910 | 104.3 GB |
| Linux Arm64 | the same | 63 | 1,620,062 | 126.4 GB |
| macOS Arm64 | kqueue, six scheduling policies | 19 | 256,290 | 36.1 GB |
| Windows x64 | WSAPoll, IOCP in three modes, RIO in three shapes | 24 | 9,603 | 1.8 GB |

Windows runs use 400 longer connections each. Thousands of short ones exhaust the client's ephemeral ports there, which says nothing about the server.

On Linux the server alone also runs under three kinds of stress.

* **strace fault injection** fails a share of its system calls: EINTR on waits, reads, writes and accepts, false EAGAIN on reads and writes, ECONNABORTED, EMFILE and ENOBUFS on accept, ENOMEM on `epoll_ctl`, and EINTR, EBUSY and EAGAIN on `io_uring_enter`.
* **A 96-descriptor limit** with 64 concurrent clients.
* **netem** on loopback with 1 ms delay, 0.5% loss and 5% reordering.

## What broke

| Finding | Found by | Before | Now |
|---|---|---|---|
| `accept` out of descriptors or buffers | Injection | Fatal, the server stopped | The acceptor pauses 10 ms and retries. Existing connections keep running |
| The process reaches its descriptor limit | 96-descriptor limit in CI | The runtime threw `OutOfMemoryException` from a contended lock in the close path, which stopped the server | The server admits fewer connections than `MaxConnections` when the limit is low and keeps 32 descriptors free. Excess connections are rejected and counted |
| `epoll_ctl` or `kevent` fails for one socket | Injection | Fatal | That connection closes with an isolated fault. Removal errors are ignored, as in libuv |
| `io_uring_enter` returns EBUSY or EAGAIN | Injection | Fatal | Flush the overflow list and resubmit, up to 1,000 times |
| The server closes while input it has not read is pending ([issue 2](https://github.com/davidfowl/rill/issues/2)) | Fuzz | The OS sent a reset and the client lost the reply or its clean end | `Close` shuts down sending, then discards input until the peer closes or `Options.LingerMs` passes |
| A peer vanishes and no FIN or reset reaches the server | Fuzz on macOS, netem on Linux | The connection was held forever | New opt-in `Options.KeepAliveSeconds`. With 2 s it reaped every such connection |
| A RIO client resets before `AcceptEx` completes | Audit against other event loops | Fatal for some error codes | Retried. Not reproduced by a test |
| A socket option fails just after accept because the peer is gone | Audit | Fatal on macOS and Windows | That socket is dropped |
| `kevent` interrupted while applying a change | Audit | Treated as a failure | Treated as applied, which it is |
| Another process could share the Windows listening port | Audit | Possible with `SO_REUSEADDR` | The listener sets `SO_EXCLUSIVEADDRUSE` |

### The descriptor limit

Pausing `accept` was not enough. With the process at its limit the .NET runtime itself failed. The stack from CI was `Monitor.Enter` in the connection close path throwing `OutOfMemoryException`, on both Linux hosts, with epoll. It did not reproduce locally in three 20-second runs. A server cannot guard every runtime operation, so it now stays below the limit instead. At startup it reads the soft descriptor limit and the descriptors already open, and caps admissions at what remains minus 32. In the final run the 96-descriptor servers rejected 275,240 to 366,622 connections each, never paused and stayed up. The injected EMFILE runs still exercise the pause, 153 to 221 times per run.

### Connections whose peer vanished

On macOS about 1% of connections were still held after every client had exited. The server's dump showed them idle with a partial frame buffered. A peek at each socket returned would-block, so the kernel itself had not seen the peer leave. The cause was the client side of the test. A client that sends data and immediately closes with a reset loses that reset on macOS loopback about 9% of the time.

| Client leaves mid-frame | Connections | Still held after 10 s |
|---|---:|---:|
| Clean close | 1,266 | 0 |
| Reset | 1,018 | 94 |
| Reset after a 5 ms pause | 1,013 | 0 |

These counts are from an earlier run. In the archived run the reset case held 162. No poller can report what the kernel does not know. The same happened on Linux once netem dropped packets, 1 or 2 connections per run. TCP keepalive is the remedy and it is off by default, as it is in nginx. Go enables it by default with a 15 s idle time.

A separate experiment, the `DEPART` lines in the same records, timed sixteen ways a client can leave, deterministically, and every host agreed. A clean close or a reset is noticed at once whether the server is writing, has replied, holds a partial frame or has just accepted. A client that shuts down sending or simply stops reading while the server is blocked in a write is held, on every poller. That is correct without a write timeout. A protocol that needs one must use a connection timer.

### Closing with input unread

A client that sends a request and then more bytes in the same write used to be reset when the server replied and closed. On Linux 586 of 751 such clients on epoll and 655 of 772 on io_uring got a reset instead of the reply followed by a clean end of stream. Those counts are from local runs before the fix.

`Close` now shuts down sending as soon as the output is flushed, so the peer sees the end of the stream at once. The server then reads and discards input until the peer closes its side, or until `Options.LingerMs` passes (1 s by default, 0 restores the old behaviour). `Abort`, faults, shutdown and a close started by the peer still close at once. In the archived run 150,399 clients across the four hosts sent unread trailing bytes and every one received its full reply and a clean end of stream.

The wait is bounded by time, not by bytes. On every backend a client that closed was released within 10 ms, one that stayed silent after 1.01 to 1.06 s and one that kept sending after 1.01 to 1.09 s. That makes 30 checks across epoll, io_uring, kqueue, WSAPoll, IOCP and RIO.

The graceful close also removes the [RIO close reset](rio-close.md) at its source. With it, RIO's immediate close recorded no reset in 302,208 closes in a [stress run](https://github.com/davidfowl/rill/actions/runs/52564999442), where it had reset about one in ten thousand. The 100 ms RIO close delay remains as a second line for closes that do not linger.

### What the injection cannot test

A false EAGAIN on an edge-triggered socket hangs the connection, and correctly so. The kernel promises a new edge after a real EAGAIN and the injected one breaks that promise. Level and one-shot modes get the false EAGAIN and pass.

## What other event loops taught us

Two research passes collected failures that libuv, mio and Tokio, Go, nginx, Netty and .NET have hit. This is how Rill stands against the ones that cause hangs, spins, leaks or use after close. "Fuzzed" means the randomized runs exercise it. "Injected" means a fault injection run targets it.

| Hazard | Rill | Evidence |
|---|---|---|
| A stale event for a closed descriptor whose number was reused ([libuv](https://github.com/libuv/libuv/blob/v1.x/src/unix/linux.c), [Go](https://github.com/golang/go/blob/master/src/runtime/netpoll_epoll.go)) | Every event carries a slot generation and stale ones are dropped | Fuzzed |
| A duplicated descriptor keeps an epoll registration alive after close ([analysis](https://idea.popcount.org/2017-03-20-epoll-is-fundamentally-broken-22)) | Sockets are close-on-exec and never duplicated. There is no delete before close | Read, not tested |
| EINTR from waits and I/O | Waits return no events and the loop recomputes its timeout. I/O retries | Injected |
| Edge-triggered sockets must drain to EAGAIN | The edge path stays runnable until EAGAIN | Fuzzed |
| One-shot re-arm racing a second owner | Publication is the last step of a turn | Fuzzed with stealing |
| EMFILE on accept spins or stalls the acceptor ([libuv](https://github.com/libuv/libuv/blob/v1.x/src/unix/stream.c), [nginx](https://github.com/nginx/nginx/blob/master/src/event/ngx_event_accept.c)) | Fixed here | Injected and real limit |
| ECONNABORTED and network errors on accept | Retried | Injected |
| SIGPIPE on write | `MSG_NOSIGNAL` on Linux, `SO_NOSIGPIPE` on macOS | Fuzzed with resets |
| kqueue change errors and EINTR ([mio](https://github.com/tokio-rs/mio/blob/master/src/sys/unix/selector/kqueue.rs)) | Fixed here | Fuzzed on macOS |
| io_uring completion queue overflow and busy submissions | The overflow flag is flushed before waiting. Busy submissions fixed here | Injected. A deliberately tiny queue is untested |
| Closing a descriptor with io_uring operations in flight | Storage is retained and counted until every completion returns | Fuzzed |
| Completions after `closesocket`, handle reuse with packets queued ([docs](https://learn.microsoft.com/en-us/windows/win32/api/winsock/nf-winsock-closesocket)) | Per-operation storage and tokens survive until the completion | Fuzzed |
| `AcceptEx` fails when the client resets first ([Go issue 6987](https://github.com/golang/go/issues/6987)) | Fixed here | Not reproduced |
| Skip-completion-on-success with layered providers | Not used. Every operation expects its packet | Read |
| RIO completion queue too small for attached request queues ([docs](https://learn.microsoft.com/en-us/windows/win32/api/mswsock/nc-mswsock-lpfn_riocreaterequestqueue)) | Sized for every connection plus lingering closes | Fuzzed at low connection counts |
| Closing with unread input resets the peer and can destroy the reply ([ASP.NET Core issue 13219](https://github.com/dotnet/aspnetcore/issues/13219)) | Fixed here | Fuzzed on every backend |

The research found no documentation for the [RIO close reset](rio-close.md). Microsoft's documented way to be sure the peer received everything is to shut down sending and read until end of stream before closing, which is what the graceful close now does.

## Still open

* **The linger has no byte limit.** A peer can make the server discard input at full speed for up to `LingerMs`.
* **One Windows client connect timed out.** In one earlier IOCP run a client's `connect` failed after 15 s while the server's ledger was clean. A SYN that matches a connection still in TIME_WAIT is a plausible cause and it is unconfirmed. The harness now tolerates two per run and reports them. The archived run had none.
* **Keepalive is off by default.** Without it or a protocol timer, half-open connections are held indefinitely.
* **No built-in write timeout.** A peer that stops reading holds its connection and its pending output.
* **Paused reads.** A connection with reads paused is not watched, so a peer that leaves is noticed only after reads resume. Inferred from the code, not tested.
* **The Windows default poller.** WSAPoll scans every socket on each call and rechecks at a 2 ms cadence. Its behaviour beyond a few hundred sockets is unmeasured here.
* **Coverage.** The fuzz drives the inline protocol interface only. The session interface, shared payloads and `sendfile`, and the sample HTTP, Redis and WebSocket parsers are not fuzzed. Windows runs are small, and no fault injection exists for Windows or macOS.
* **Cost.** The fixes add a try block around interest changes and nothing to a successful accept. Their effect on the benchmarks is unmeasured.

## Reproduce

```sh
dotnet build tests/Rill.Tests -c Release
T=tests/Rill.Tests/bin/Release/net11.0/Rill.Tests.dll
# backend,policy,workers,timers  seconds  seed  [clients]
dotnet $T chaos poll,Balanced,2,Heap 15 1
dotnet $T chaos uring,Steal,2,HierarchicalWheel 15 2
dotnet $T chaos-departures poll,Balanced,2,Heap
# Fail every 50th accept after the 20th with EMFILE, in the server only
CHAOS_WRAP="strace -f -qq -o /dev/null -e trace=accept4 -e inject=accept4:error=EMFILE:when=20+50" \
  dotnet $T chaos poll,Balanced,2,Heap 15 3 4
# A real descriptor limit. Rejected connections look like drops to the clients.
CHAOS_EXTRA_FAULTS=1 CHAOS_WRAP="prlimit --nofile=96" dotnet $T chaos poll,Balanced,2,Heap 15 5 64
```

Backends are `poll` (the platform default), `epoll-level`, `epoll-edge`, `epoll-oneshot`, `uring`, `uring-batch`, `iocp`, `iocp-zero`, `iocp-posted`, `rio` and `rio-512`. `CHAOS_KEEPALIVE` sets the keepalive seconds and `CHAOS_DRAIN_SECONDS` how long to wait for the server to notice that every client has gone.
