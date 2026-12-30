# Why did RIO reset one close in ten thousand?

[Diagnosis run](https://github.com/davidfowl/rill/actions/runs/52399699885) at [55f34ff](https://github.com/davidfowl/rill/commit/55f34ff1aee7d3a20562857605f4ad35f29f6296) · [Fix run](https://github.com/davidfowl/rill/actions/runs/52402164154) at [b02a66a](https://github.com/davidfowl/rill/commit/b02a66a9f1b331afef01da05aec0da27f8d7046d) · [Diagnosis records](../benchmarks/results/windows-rio-close/diagnosis) · [Fix records](../benchmarks/results/windows-rio-close/fix)

**Calling closesocket on a RIO socket straight after its last send completed reset about one connection in ten thousand.** The first fix shut down the send side at once and closed the handle 100 ms later, which recorded no reset in 589,440 closes. A [graceful close on every backend](#later-the-graceful-close-removes-the-cause) has since removed the cause, and the delay remains only as a fallback.

## How it showed up

One WebSocket trial of the [collector trace](rio-gc.md) failed. A client received a connection reset while waiting for the reply to its close frame. A re-run passed.

## The stress

The [driver](../benchmarks/Rill.Benchmarks/CloseStress.cs) opens 128 WebSockets against a two-worker server, then closes them one at a time. For each socket it sends an update, checks the reply, sends a close frame, reads the two-byte close reply and reads once more. A clean server close ends in end of stream. Each run lasts 30 seconds and repeats three times per variant. On Windows a reset discards bytes the client has not read yet, so a reset can also swallow the close reply.

| Variant, diagnosis run | Closes | Clean | Reset after the reply | Reset before the reply |
|---|---:|---:|---:|---:|
| IOCP | 180,224 | 180,224 | 0 | 0 |
| IOCP, every send posted | 178,304 | 178,304 | 0 | 0 |
| RIO | 195,840 | 195,820 | 13 | 7 |
| RIO, protocol without timers | 191,104 | 191,088 | 11 | 5 |

## What it is not

* **Not the collector.** An earlier run of this stress, not archived, saw the same rate with no collections, with induced collections and with allocation churn.
* **Not a cancellation race.** The server counted every RIO socket it closed. All of them had no receive or send outstanding at the time.
* **Not Rill's scheduling.** Post-only IOCP takes the same path through the scheduler with ordinary overlapped sockets and never reset.
* **Not connection timers.** Removing them changed nothing.
* **Not position in the batch.** Failures fell on arbitrary sockets at arbitrary times.
* **Not fixed by a send shutdown alone.** Calling `shutdown(SD_SEND)` immediately before closesocket, in another unarchived run, left the rate unchanged.

That leaves the registered socket itself. The likely explanation is that a RIO send completes before the peer has acknowledged the data and that closing the socket then aborts it. This is an inference from the measurements. It was not confirmed from Windows documentation or a packet capture.

## The change

When a connection finishes with nothing outstanding, the worker calls `shutdown(SD_SEND)`, which sends FIN after the data, and queues the handle. It calls closesocket once `RioCloseDelayMs` has passed, 100 ms by default. The worker shortens its wait so due handles are closed on time. Shutdown and cancellation still close at once.

| Variant, fix run | Closes | Clean | Reset after the reply | Reset before the reply |
|---|---:|---:|---:|---:|
| IOCP | 273,536 | 273,536 | 0 | 0 |
| RIO, immediate close | 283,776 | 283,764 | 7 | 5 |
| RIO, 10 ms delay | 292,480 | 292,480 | 0 | 0 |
| RIO, 100 ms delay | 296,960 | 296,960 | 0 | 0 |

## Later: the graceful close removes the cause

[Stress run](https://github.com/davidfowl/rill/actions/runs/52564999442) at [04299c4](https://github.com/davidfowl/rill/commit/04299c4c949fce0a937a2159c2ef577095bbd7f2)

`Close` now shuts down sending and waits for the peer's end of stream before closing the socket, on every backend ([reliability study](reliability.md#closing-with-input-unread)). With that in place the immediate RIO close recorded no reset in 302,208 closes, and neither did the 10 ms and 100 ms delays in 300,032 and 289,152. The delay stays as a second line for closes that do not linger, such as `LingerMs = 0`.

## Costs and limits

* A closed socket keeps its handle and request queue for the delay. Each worker bounds these at 1,024 and sizes its completion queue for that many extra sockets. Past the bound the oldest closes early, with the old risk of a reset.
* The delay is a timer, not a wait for the peer's FIN. It worked on loopback at 10 ms. A slow or distant peer may need longer than 100 ms, which is untested. A protocol `Close` no longer depends on it, because the graceful close waits for the peer's end of stream. The timer now matters only when `LingerMs` is 0 or the linger times out.
* A connection that Rill closes while a request is still outstanding is closed at once, as before. Those were not seen in the stress and their reset behaviour is unmeasured.
* The two runs used different hosts, an EPYC 7763 and an EPYC 9V74.

## Reproduce

Dispatch the [workflow](../.github/workflows/rio-close.yml), or on a Windows x64 host:

```powershell
$env:DOTNET_gcServer = '1'; $env:DOTNET_TieredCompilation = '0'
$env:RILL_API = 'inline-timed'; $env:RILL_TIMERS = 'HierarchicalWheel'; $env:RILL_GC = 'server'
$env:RILL_RIO = '1'; $env:RILL_IOCP = '0'
$env:RILL_RIO_CLOSE_DELAY_MS = '0'   # 0 closes immediately, the default is 100
dotnet build benchmarks/Rill.Benchmarks -c Release
dotnet benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll close-stress 30
```
