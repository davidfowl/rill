# WebSocket sender and worker placement

Medians of 3 fresh processes per setting. Server CPUs 1,3 and client CPUs 0,2. Ranges include all runs. Each run used 4,096 sessions with four verified idle expirations.

| Placement | Order | k updates/s | Range | p99 µs | Server µs/update | Kernel µs/update | Client µs/update | Voluntary switches/1k | Polls/update | Guest steal % | Max steal % |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| mask | shuffle | 239.8 | 189.4–246.5 | 606 | 5.70 | 4.44 | 8.07 | 162 | 0.55 | 1.9 | 10.9 |
| mask | paired | 223.5 | 221.1–252.6 | 596 | 5.78 | 4.28 | 8.58 | 278 | 0.81 | 1.3 | 3.8 |
| aligned | shuffle | 221.5 | 132.6–240.2 | 927 | 6.24 | 4.74 | 8.49 | 144 | 0.55 | 3.9 | 18.9 |
| aligned | paired | 219.7 | 207.7–241.5 | 501 | 5.66 | 4.13 | 8.99 | 395 | 0.85 | 1.2 | 1.9 |
| crossed | shuffle | 177.1 | 138.3–244.3 | 1708 | 7.31 | 5.63 | 10.24 | 159 | 0.54 | 9.6 | 19.4 |
| crossed | paired | 232.6 | 231.1–234.9 | 585 | 5.52 | 4.09 | 8.48 | 367 | 0.85 | 2.3 | 3.0 |

Paired order had more voluntary server context switches per thousand updates in 9 of 9 comparisons within the same round and placement. Kernel time is total server CPU less user CPU. Steal is guest-wide. No rates were adjusted.
