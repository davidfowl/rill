# WebSocket server CPU samples

Two diagnostic runs per server, in execution order. User and kernel time come from process counters over verified updates. Sample counts cover the first eight seconds after warm-up. The process timer advances on user CPU. Signals can arrive on another thread or at system call return. Counts cannot estimate kernel costs or predict speedups.

| Server | Period µs | Verified updates | User µs/update | Kernel µs/update | Samples | Unknown or `_init` |
|---|---:|---:|---:|---:|---:|---:|
| Rill 1 | 1379 | 2102268 | 0.704 | 5.133 | 1092 | 202 |
| C++ epoll 1 | 1379 | 2174350 | 0.340 | 5.335 | 541 | 148 |
| C++ epoll 2 | 2131 | 2648487 | 0.317 | 5.260 | 397 | 114 |
| Rill 2 | 2131 | 2109234 | 0.711 | 5.172 | 755 | 158 |

## Rill

Ten most frequent locations across both runs. The executable and common protocol use the nearest preceding text symbol. Other libraries use the dynamic linker. Inlined code shares a symbol with its caller.

| Image | Symbol | Run 1 | Run 2 | Combined share |
|---|---|---:|---:|---:|
| linux-vdso.so.1 | `unknown` | 106 | 84 | 10.3% |
| libc.so.6 | `send` | 100 | 72 | 9.3% |
| RillAot | `Rill_Rill_Server_2_Shard<RillAot_MatchedProtocol__RillAot_MatchedState>__NotifyOwned` | 107 | 62 | 9.1% |
| libc.so.6 | `recv` | 91 | 69 | 8.7% |
| libc.so.6 | `unknown` | 85 | 65 | 8.1% |
| RillAot | `Rill_Rill_Server_2_Shard<RillAot_MatchedProtocol__RillAot_MatchedState>__Service` | 91 | 50 | 7.6% |
| RillAot | `RillAot_MatchedProtocol__OnRead` | 52 | 42 | 5.1% |
| RillAot | `Rill_Rill_Timers__Schedule` | 52 | 39 | 4.9% |
| RillAot | `Rill_Rill_Server_2_Shard<RillAot_MatchedProtocol__RillAot_MatchedState>__Loop` | 44 | 33 | 4.2% |
| librill_wire.so | `wire_step` | 34 | 36 | 3.8% |

## C++ epoll

Ten most frequent locations across both runs. The executable and common protocol use the nearest preceding text symbol. Other libraries use the dynamic linker. Inlined code shares a symbol with its caller.

| Image | Symbol | Run 1 | Run 2 | Combined share |
|---|---|---:|---:|---:|
| libc.so.6 | `send` | 113 | 76 | 20.1% |
| librill_wire.so | `wire_step` | 83 | 86 | 18.0% |
| libc.so.6 | `recv` | 83 | 56 | 14.8% |
| libc.so.6 | `unknown` | 72 | 60 | 14.1% |
| linux-vdso.so.1 | `unknown` | 53 | 46 | 10.6% |
| cpp-matched | `_ZL4loopib.constprop.0` | 63 | 27 | 9.6% |
| cpp-matched | `_ZL7refreshRN7seastar9timer_setI8Deadl…nIlSt5ratioILl1ELl1000000000EEEEEE` | 21 | 12 | 3.5% |
| libc.so.6 | `epoll_pwait` | 16 | 12 | 3.0% |
| cpp-matched | `_init` | 19 | 5 | 2.6% |
| libc.so.6 | `clock_gettime` | 5 | 6 | 1.2% |
