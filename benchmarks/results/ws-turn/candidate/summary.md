# WebSocket server CPU samples

Two diagnostic runs per server, in execution order. User and kernel time come from process counters over verified updates. Sample counts cover the first eight seconds after warm-up. The process timer advances on user CPU. Signals can arrive on another thread or at system call return. Counts cannot estimate kernel costs or predict speedups.

| Server | Period µs | Verified updates | User µs/update | Kernel µs/update | Samples | Unknown or `_init` |
|---|---:|---:|---:|---:|---:|---:|
| Rill 1 | 1379 | 1910457 | 0.717 | 5.606 | 904 | 190 |
| C++ epoll 1 | 1379 | 1925761 | 0.441 | 5.748 | 561 | 155 |
| C++ epoll 2 | 2131 | 1909433 | 0.419 | 5.808 | 363 | 82 |
| Rill 2 | 2131 | 1908867 | 0.723 | 5.605 | 617 | 137 |

## Rill

Ten most frequent locations across both runs. The executable and common protocol use the nearest preceding text symbol. Other libraries use the dynamic linker. Inlined code shares a symbol with its caller.

| Image | Symbol | Run 1 | Run 2 | Combined share |
|---|---|---:|---:|---:|
| linux-vdso.so.1 | `unknown` | 98 | 73 | 11.2% |
| libc.so.6 | `send` | 92 | 61 | 10.1% |
| libc.so.6 | `unknown` | 75 | 50 | 8.2% |
| libc.so.6 | `recv` | 77 | 44 | 8.0% |
| RillAot | `Rill_Rill_Server_2_Shard<RillAot_MatchedProtocol__RillAot_MatchedState>__Service` | 72 | 46 | 7.8% |
| RillAot | `Rill_Rill_Timers__Schedule` | 51 | 35 | 5.7% |
| RillAot | `Rill_Rill_Server_2_Shard<RillAot_MatchedProtocol__RillAot_MatchedState>__Loop` | 49 | 33 | 5.4% |
| RillAot | `Rill_Rill_Server_2_Shard<RillAot_MatchedProtocol__RillAot_MatchedState>__QueueReady` | 49 | 32 | 5.3% |
| RillAot | `RillAot_MatchedProtocol__OnRead` | 43 | 33 | 5.0% |
| RillAot | `Rill_Rill_Server_2_Slots<RillAot_MatchedProtocol__RillAot_MatchedState>__Entry` | 24 | 14 | 2.5% |

## C++ epoll

Ten most frequent locations across both runs. The executable and common protocol use the nearest preceding text symbol. Other libraries use the dynamic linker. Inlined code shares a symbol with its caller.

| Image | Symbol | Run 1 | Run 2 | Combined share |
|---|---|---:|---:|---:|
| librill_wire.so | `wire_step` | 125 | 77 | 21.9% |
| libc.so.6 | `send` | 99 | 65 | 17.7% |
| libc.so.6 | `unknown` | 89 | 49 | 14.9% |
| libc.so.6 | `recv` | 67 | 48 | 12.4% |
| cpp-matched | `_ZL4loopib.constprop.0` | 58 | 47 | 11.4% |
| linux-vdso.so.1 | `unknown` | 49 | 30 | 8.5% |
| cpp-matched | `_ZL7refreshRN7seastar9timer_setI8Deadl…nIlSt5ratioILl1ELl1000000000EEEEEE` | 34 | 30 | 6.9% |
| cpp-matched | `_init` | 12 | 2 | 1.5% |
| libc.so.6 | `clock_gettime` | 6 | 7 | 1.4% |
| libc.so.6 | `epoll_pwait` | 8 | 3 | 1.2% |
