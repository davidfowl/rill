# Four epoll workers and a listener at idle

Each of the 4,096 WebSockets has a five-minute deadline. The client checks state before and after the pause. Each entry is the median of three trials. Traced waits and passive measurements come from separate processes.

| Version | Timeouts in 3.25 s under strace | Passive interval ms | Voluntary switches | Involuntary switches | CPU ticks | RSS MiB |
|---|---:|---:|---:|---:|---:|---:|
| before | 633 | 3257 | 650 | 0 | 2 | 4.67 |
| after | 15 | 3265 | 15 | 0 | 0 | 4.67 |

The process CPU clock reports 100 ticks per second. A zero delta can hide work within a tick. The trace counts completed epoll calls that timed out. It excludes calls still waiting at detach. RSS is sampled before the passive interval.
