# WebSocket upgrade and idle memory

All six servers use the same native application protocol. Four rounds alternate provider order. Each process holds 1, then 1,024, then 4,096 upgraded connections with a five-minute deadline per connection. Each session must reply both before and after its snapshot.

Values are medians in MiB. The last column counts trials with total process RSS strictly below 7 MiB at 4,096 sessions. The mapping column includes resident pages of libcrypto, libssl and libnettle. These pages are included in RSS.

| Server | Provider | RSS at 1 | RSS at 1,024 | RSS at 4,096 | Range at 4,096 | PSS at 4,096 | Private at 4,096 | Mapping at 4,096 | Under 7 MiB |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | OpenSSL | 9.44 | 9.65 | 10.23 | 10.18–10.27 | 4.81 | 4.42 | 4.15 | 0/4 |
| Rill | Nettle | 5.18 | 5.39 | 5.97 | 5.95–6.00 | 3.92 | 3.80 | 0.28 | 4/4 |
| Tokio | OpenSSL | 7.58 | 9.21 | 14.08 | 14.07–14.15 | 8.54 | 8.13 | 4.15 | 0/4 |
| Tokio | Nettle | 3.33 | 4.95 | 9.82 | 9.79–9.87 | 7.62 | 7.48 | 0.29 | 0/4 |
| C++ epoll | OpenSSL | 8.32 | 9.16 | 11.57 | 11.55–11.58 | 4.97 | 4.30 | 4.15 | 0/4 |
| C++ epoll | Nettle | 3.98 | 4.82 | 7.24 | 7.23–7.28 | 4.04 | 3.65 | 0.29 | 0/4 |
| libuv | OpenSSL | 6.89 | 8.31 | 12.50 | 12.49–12.51 | 7.29 | 6.90 | 4.15 | 0/4 |
| libuv | Nettle | 2.59 | 4.01 | 8.20 | 8.18–8.21 | 6.36 | 6.26 | 0.30 | 0/4 |
| Netty | OpenSSL | 79.51 | 110.69 | 141.49 | 135.87–141.79 | 135.32 | 134.86 | 4.15 | 0/4 |
| Netty | Nettle | 75.29 | 104.09 | 138.90 | 136.28–140.98 | 136.14 | 135.96 | 0.28 | 0/4 |
| Kestrel | OpenSSL | 58.02 | 66.22 | 84.96 | 84.95–85.06 | 58.95 | 42.76 | 4.15 | 0/4 |
| Kestrel | Nettle | 53.72 | 61.88 | 80.70 | 80.50–80.91 | 58.05 | 42.22 | 0.28 | 0/4 |

## Paired differences at 4,096 connections

OpenSSL minus Nettle within each round, then the median difference in MiB. Metrics overlap and should be read separately.

| Server | RSS | PSS | Private | Anonymous | Mapping |
| --- | ---: | ---: | ---: | ---: | ---: |
| Rill | 4.26 | 0.87 | 0.59 | 0.71 | 3.87 |
| Tokio | 4.28 | 0.93 | 0.66 | 0.71 | 3.86 |
| C++ epoll | 4.33 | 0.93 | 0.65 | 0.71 | 3.86 |
| libuv | 4.30 | 0.93 | 0.65 | 0.72 | 3.85 |
| Netty | 2.86 | -0.54 | -0.82 | -0.76 | 3.87 |
| Kestrel | 4.31 | 0.92 | 0.60 | 0.65 | 3.87 |
