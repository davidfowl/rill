# What does the collector see from each I/O backend?

[First trace](https://github.com/davidfowl/rill/actions/runs/52369957293) at [3b2c976](https://github.com/davidfowl/rill/commit/3b2c976134df22171bd4e627cd6ceec3e93b960b) · [Second trace](https://github.com/davidfowl/rill/actions/runs/52371810639) at [e0ddcf2](https://github.com/davidfowl/rill/commit/e0ddcf28fae52aa937705b4c6cf68c9ef71bc7fe) · [Records before](../benchmarks/results/windows-rio-gc/before) · [Records after](../benchmarks/results/windows-rio-gc/after)

**The first trace found three problems in the RIO design and the second shows them gone.** Registered memory now comes from native aligned allocations. A server that allocates nothing performs no collection, no Rill object is pinned in a young generation and registering buffers adds nothing to the managed heaps.

## What we expected

RIO needs buffers that stay at a fixed address for as long as they are registered. The first design allocated every registered page as a managed array on the pinned object heap (POH) and also held a pinned handle to it. We expected the following.

1. A quiet server never collects, because the steady state allocates nothing.
2. Registered pages are never seen by a gen 0 or gen 1 collection. The POH is only collected with gen 2.
3. No pinned object sits in a young generation, where it would stop the collector from compacting around it.
4. The POH does not fragment, because pages are retained until shutdown.
5. Traffic stays correct while collections run, including compacting gen 2 collections.

## How the trace was taken

The [recorder](../benchmarks/Rill.Benchmarks/GcStudy.cs) runs inside the benchmark server. It listens to the runtime's GC events at verbose level and records each collection's generation, reason, pause, heap sizes and every object reported pinned, by type and size. It allocates only while handling a GC event. The [workflow](../.github/workflows/rio-gc.yml) also saves an EventPipe `.nettrace` of the server for each first-round trial as a run artifact, which PerfView can open.

Each trial runs the three [application checks](windows-rio.md#application-checks) against ordinary IOCP and against RIO with 512-byte receives, 64 KiB bulk sends and 128 prewarmed sends per worker. Two workers, Server GC with background collection enabled, disabled tiering. Three modes run twice each with the server order reversed.

* **quiet** adds nothing.
* **induced** forces a blocking collection every 250 ms, cycling gen 0, gen 1, gen 0 and a compacting gen 2.
* **churn** adds a thread allocating about 32 MB/s with a ring of survivors, so the runtime picks its own collections.

The clients verify every reply in all modes. The two traces ran on different hosts, a Xeon 6973P-C and an EPYC 9V45. Compare IOCP with RIO inside a trace and compare pins and heap sizes across them. Do not compare rates or pauses across the two.

## What the first trace showed

| Expectation | Result |
|---|---|
| A quiet server never collects | **Failed.** HTTP and WebSocket each ran one gen 2 collection at startup in both rounds. IOCP ran none. |
| Pages are invisible to young collections | Held. The 8,215-byte page arrays appeared only in gen 2. |
| Nothing pinned in a young generation | **Failed.** Every gen 0 and gen 1 collection pinned two 56-byte arrays and one 120-byte array. |
| The POH does not fragment | Held. Fragmentation was zero in every record. |
| Traffic stays correct | Held in all 36 trials. |

**Registering buffers triggered a full collection.** The startup gen 2 collections had reason 4, the large and pinned object allocation budget. They paused 1.0 to 1.6 ms on a nearly empty heap and pinned 264 and 400 objects. Under induced collections and churn, RIO ran four more of them per mode. A pool that grows during traffic would do the same, and a full blocking collection in a server with a large heap costs far more than it did here.

**Three small buffers never left gen 0.** The 56-byte arrays are each worker's notification OVERLAPPED and the 120-byte array is the acceptor's AcceptEx buffer. They were ordinary arrays pinned by a handle. The collector can leave a pinned young object in gen 0 instead of promoting it. These three were reported pinned in every collection of every generation for the whole run.

**Each registered page cost twice its size.** An array needs padding to guarantee one aligned page inside it, so a 4,096-byte registration committed 8,191 bytes. The POH held 2,153,608 bytes for 1,064,960 registered on Redis, and 3,311,352 for 1,572,864 on WebSocket. Every gen 2 collection also visited a pinned handle per page, 258 to 381 of them here, growing with the number of sockets.

## The change

* Registered pages are allocated with `NativeMemory.AlignedAlloc` and freed after `RIODeregisterBuffer`. They are outside the managed heaps, need no handle and no padding.
* The notification OVERLAPPED and the AcceptEx buffer are allocated on the POH.

If a queue cannot be disposed because a completion is still owed, its native pages are leaked on purpose. The kernel may still write to them. The managed arrays were kept alive by their handles in that case too.

## What the second trace showed

| Measurement | Before | After |
|---|---:|---:|
| Collections in a quiet RIO server, Redis / HTTP / WebSocket | 0 / 1 / 1 | 0 / 0 / 0 |
| Gen 2 collections caused by the allocation budget, all modes | 12 | 0 |
| Rill objects pinned per young collection | 3 | 0 |
| Objects pinned per gen 2 collection, WebSocket | 400 to 421 | 37 |
| POH bytes after the last collection, Redis | 2,153,608 | 17,680 |
| POH bytes after the last collection, WebSocket | 3,311,352 | 156,640 |
| Registered bytes, Redis / HTTP / WebSocket | 1,064,960 / 1,581,056 / 1,572,864 | unchanged |

The objects still pinned in gen 2 are the three small buffers, now on the POH, and the completion cell pages of 4,632 bytes that IOCP also uses. Two more pinned objects appear in most collections on every backend, a 4,120-byte array and a 24-byte object. Neither belongs to Rill. A bare .NET process that only induces collections reports the 24-byte object, and adding a blocked `Console.ReadLine` adds the array. The benchmark host waits on its console the same way.

Median pauses in the second trace were close for the two backends. Under induced collections gen 0 took 274 µs with RIO and 310 µs with IOCP, and compacting gen 2 took 550 and 519 µs. Under churn the runtime's own gen 2 collections took 2,596 and 2,492 µs. Within that job RIO served 1.86 to 1.93 million Redis GETs/s in every mode against 1.06 to 1.11 million for IOCP. The heaps here are a few megabytes, so these pauses say little about a server with a large live set.

## Linux with epoll and io_uring

[Trace](https://github.com/davidfowl/rill/actions/runs/52389337702) at [aec175f](https://github.com/davidfowl/rill/commit/aec175f00be1fa789a59db9e7a41e9faf8bbded0) · [EPYC 7763 records](../benchmarks/results/linux-gc/x64) · [Neoverse N2 records](../benchmarks/results/linux-gc/arm64)

**The default epoll path met every expectation on both hosts.** It needed no change. The same three modes and workloads ran with Level epoll and with io_uring, two rounds each with the order reversed.

| Expectation | epoll | io_uring |
|---|---|---|
| A quiet server never collects | Held, 0 collections in 6 trials per host | Held, 0 in 6 |
| No collection caused by Rill's own allocations | Held. Every collection was induced or caused by the churn thread | Held |
| Nothing held pinned in a young generation | Held | Held |
| The POH does not fragment | Held, zero in every record | Held |
| Traffic stays correct | Held in all 18 trials per host | Held in all 18 |

epoll keeps no pinned memory at all. Rill passes spans to `read` and `write`, which pin the array only for the duration of the call. The trace shows this as an occasional pinned 1,160-byte array in the Redis check, the 1,136-byte reply for a pipeline of 16 GETs caught inside a send. It appeared in 7 of 40 young Redis collections on each host and never in the HTTP or WebSocket checks' young collections. The POH held 8,184 bytes with epoll in the Redis and WebSocket checks, which is the runtime's own. The HTTP check adds the sample's 1 MiB response body, allocated pinned by the sample.

io_uring pins its completion cell pages by handle. They are POH arrays of 8,728 bytes, one per 64 connections, and were reported only in gen 2, 16 per collection at 1,024 WebSockets. Its POH grew to 147,832 bytes there. That growth did not trigger a collection in any trial. At far higher connection counts the same allocation budget that affected RIO could apply, and that is unmeasured.

Median pauses were alike for the two backends on each host. On the EPYC, induced gen 0 took 346 µs for both and compacting gen 2 took 707 µs with epoll and 739 µs with io_uring. Under churn the runtime's gen 2 collections took 3,330 and 3,214 µs. Rates held in every mode. epoll served 1.95 to 2.03 million Redis GETs/s quiet, 1.96 to 2.03 million under induced collections and 1.98 to 2.01 million under churn.

## Still open

* **One RIO trial failed with a connection reset.** A re-run of the Windows job at aec175f, with RIO sources unchanged since the second trace, failed its first attempt. In the WebSocket check under induced collections, a client received a reset while waiting for the reply to its close frame. The [next attempt](https://github.com/davidfowl/rill/actions/runs/52389337702) passed. That is one failure in six runs of that trial and none in the other RIO WebSocket trials recorded so far. The cause is unknown. It may be a race in the RIO close path that a collection pause exposes.

* On IOCP, every young collection reported one 1,048-byte connection table page pinned, and the WebSocket check also reported 2,072-byte dictionary entry arrays. RIO did not. These look like references held across a blocking native call. They predate this work and were not investigated.
* Receive ranges and send pages are still registered one page at a time. Registering a few large native blocks and carving ranges from them would reduce the number of registrations. That is a kernel cost, not a collector one, and is unmeasured.
* The archived records have no offline validator yet. The numbers above were computed from the `GCMEM`, `GCLOG` and `GCPIN` lines in the logs.

## Reproduce

Push a change to the recorder or the RIO sources on a `perf/` or `claude/` branch, or dispatch the workflow. On Linux, set `RILL_RING=1` for io_uring or leave it unset for epoll, with the same `RILL_GC_STUDY` values. On a Windows x64 host with the .NET 11 SDK:

```powershell
$env:DOTNET_gcServer = '1'; $env:DOTNET_TieredCompilation = '0'
$env:RILL_API = 'inline-timed'; $env:RILL_TIMERS = 'HierarchicalWheel'; $env:RILL_GC = 'server'
$env:RILL_RIO = '1'; $env:RILL_IOCP = '0'
$env:RILL_RIO_RECEIVE = '512'; $env:RILL_RIO_BULK = '65536'; $env:RILL_RIO_WARM = '128'
$env:RILL_GC_STUDY = 'induced'   # quiet, induced or churn
$env:RILL_GC_TRACE = 'trace'     # optional .nettrace prefix
dotnet build benchmarks/Rill.Benchmarks -c Release
dotnet benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll bench 1 3 4 2 all Balanced 2> gc.log
```
