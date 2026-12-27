# HTTP source alignment

Medians over three trials on the same runner. Every response is an ordinary write of the same 84-byte header and 1 MiB body. Each process starts fresh with four worker and client pairs and eight active clients. The warm-up lasts two seconds and the measurement lasts four. Linux SCHED_BATCH applies to both processes.

Original uses the managed array loaded from the file. Controlled offsets use one pinned copy prepared before listening. Offset is measured in bytes from a 4 KiB page boundary to the start of the response, including its header. CPU is per complete response. Progress compares the slowest and fastest client.

| Placement | Offset | Gbit/s | Range | Over 80 | Server µs | User µs | Kernel µs | Client µs | p99 µs | Progress | Active RSS MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill original | 88 | 127.92 | 127.80–129.48 | 3/3 | 160.17 | 1.31 | 158.71 | 99.12 | 895 | 96.7% | 7.75 |
| Rill pinned | 0 | 131.03 | 130.72–131.07 | 3/3 | 157.26 | 1.60 | 155.60 | 98.12 | 869 | 97.2% | 8.77 |
| Rill pinned | 8 | 130.13 | 128.59–130.45 | 3/3 | 158.33 | 1.45 | 156.88 | 99.23 | 839 | 97.3% | 8.81 |
| Rill pinned | 16 | 131.15 | 129.46–132.72 | 3/3 | 156.52 | 1.44 | 155.08 | 97.26 | 902 | 96.6% | 8.85 |
| Rill pinned | 32 | 130.73 | 128.96–132.12 | 3/3 | 157.83 | 1.60 | 156.23 | 97.26 | 895 | 98.1% | 8.75 |
| Rill pinned | 64 | 128.74 | 125.63–130.46 | 3/3 | 160.60 | 1.34 | 158.97 | 99.24 | 816 | 98.1% | 8.74 |
| Rill pinned | 128 | 131.90 | 129.73–132.86 | 3/3 | 155.64 | 1.27 | 154.37 | 97.87 | 824 | 98.5% | 8.87 |
| Rill pinned | 512 | 132.03 | 127.88–133.84 | 3/3 | 156.28 | 1.43 | 154.85 | 96.72 | 828 | 96.8% | 8.83 |
| Rill pinned | 2048 | 132.11 | 130.25–133.23 | 3/3 | 155.86 | 1.45 | 154.28 | 97.15 | 827 | 97.1% | 8.73 |
| Rill pinned | 4080 | 128.53 | 127.43–130.05 | 3/3 | 159.45 | 1.31 | 158.14 | 98.11 | 863 | 98.9% | 8.84 |
| Tokio | — | 128.81 | 126.25–134.77 | 3/3 | 159.21 | 1.63 | 157.58 | 100.03 | 908 | 98.4% | 5.71 |
| C++ epoll | — | 131.32 | 131.20–135.16 | 3/3 | 156.96 | 0.64 | 156.32 | 97.04 | 827 | 98.9% | 6.64 |
