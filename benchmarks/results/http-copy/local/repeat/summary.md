# Pinned offset 88 versus the original array

Twelve additional four-second pairs with the same executable hashes. Each source runs first six times. Original array offsets were 88. All values use the [same definitions](../summary.md) as the first rotation.

| Source | Gbit/s | Range | Over 80 | Server µs | System µs | Client µs | p99 µs | Progress | RSS MiB | Rate change | System change | Joint wins |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill array | 108.91 | 93.60–127.89 | 12/12 | 186.59 | 181.36 | 113.09 | 1348 | 69.7% | 4.91 | — | — | — |
| Rill offset 88 | 115.28 | 91.92–140.30 | 12/12 | 185.93 | 179.65 | 106.79 | 1264 | 69.1% | 4.94 | -0.89% | 3.80% | 4/12 |
