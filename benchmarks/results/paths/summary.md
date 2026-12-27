# Rill and Tokio on native TCP

4 trials per case on Linux x64 with two workers. Each fresh server warms up for 2 seconds. Rill uses Server GC and the Balanced scheduler. Values are medians except for ranges and total late responses.

Buffer sends ordinary immutable bytes. Shared uses Linux memfd and sendfile on both runtimes. The Rill default quantum is 64 KiB. Bulk sets it to 512 KiB. At low queue depth each turn can use four times the quantum.

## 1 MiB HTTP object

3 measured seconds per trial.

| Implementation | Gbit/s | Range | CPU µs/op | p99 ms | p99.9 ms | End RSS MiB | Responses ≥50 ms |
|---|---:|---:|---:|---:|---:|---:|---:|
| Rill · buffer | 51.65 | 50.64–53.71 | 321.244 | 3.026 | 10.854 | 33.51 | 1 |
| Rill · buffer · bulk | 73.03 | 66.25–81.67 | 226.946 | 2.832 | 9.713 | 34.20 | 3 |
| Rill · shared | 68.61 | 64.33–70.32 | 242.651 | 1.990 | 6.806 | 33.46 | 0 |
| Rill · shared · bulk | 62.98 | 56.61–70.60 | 263.825 | 2.833 | 7.354 | 34.14 | 17 |
| Tokio · buffer | 68.13 | 57.51–76.94 | 242.687 | 3.277 | 10.008 | 2.71 | 16 |
| Tokio · shared | 59.00 | 57.38–60.01 | 281.630 | 2.875 | 6.505 | 2.72 | 0 |

## Downloads with 1,000 small requests/s

3 measured seconds per trial.

| Implementation | Gbit/s | Range | CPU cores | Object p99 ms | Probe RTT p99 ms | Scheduled p99 ms | Scheduled p99.9 ms | Probes ≥50 ms |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill · buffer | 52.26 | 50.54–55.47 | 1.978 | 2.905 | 2.090 | 6.426 | 21.954 | 0 |
| Rill · buffer · bulk | 72.27 | 57.76–76.07 | 1.959 | 2.501 | 3.931 | 15.777 | 26.184 | 4 |
| Rill · shared | 71.96 | 64.80–78.64 | 1.985 | 1.893 | 1.298 | 3.832 | 17.474 | 0 |
| Rill · shared · bulk | 67.44 | 55.26–76.04 | 1.962 | 2.792 | 3.210 | 7.519 | 16.378 | 0 |
| Tokio · buffer | 72.80 | 61.38–76.64 | 1.952 | 2.421 | 3.466 | 32.495 | 53.783 | 71 |
| Tokio · shared | 59.58 | 53.04–64.96 | 1.980 | 2.534 | 2.499 | 4.512 | 10.630 | 0 |

## Pipelines of 16 GETs

3 measured seconds per trial.

| Implementation | M GET/s | Range | CPU µs/op | p99 ms | p99.9 ms | End RSS MiB | Responses ≥50 ms |
|---|---:|---:|---:|---:|---:|---:|---:|
| Rill | 3.47 | 2.93–4.12 | 0.531 | 0.324 | 1.392 | 35.64 | 9 |
| Tokio | 3.35 | 3.08–3.74 | 0.547 | 0.274 | 1.018 | 1.89 | 16 |
| Rill 0.4 | 3.81 | 3.25–3.99 | 0.476 | 0.277 | 1.169 | 35.18 | 0 |

## 1,024 stateful WebSockets

6 measured seconds per trial.

| Implementation | updates/s | Range | CPU µs/op | p99 ms | p99.9 ms | End RSS MiB | Responses ≥50 ms |
|---|---:|---:|---:|---:|---:|---:|---:|
| Rill | 2559.68 | 2559.65–2559.92 | 8.789 | 5.081 | 6.159 | 42.07 | 0 |
| Tokio | 2559.76 | 2559.69–2559.97 | 7.161 | 8.127 | 15.639 | 3.03 | 0 |
| Rill 0.4 | 2559.88 | 2559.83–2559.94 | 8.789 | 7.761 | 12.971 | 41.89 | 0 |

In the mixed workload eight clients continuously download and verify the full response while four more request a two-byte body every four milliseconds, staggered by one millisecond. Scheduled latency includes client wake-up and any backlog. RTT starts right before sending. CPU cores include both types of work.

Cache latency covers each 16-command pipeline. WebSocket load is paced at 2,560 updates/s with 128 active clients and 896 dormant ones. The client rechecks every session. All clients share the host CPU quota with the server. These results measure implementations on one machine, including runtime and kernel costs.
