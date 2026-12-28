# C# WebSocket counter comparison

Four rounds with alternating order, two server workers and two client senders on separate CPU pairs. Each number is a median. Saturation measures from dispatch, including masking and verification. The separate 300K/s trial measures from scheduled arrival and counts verified replies before the four-second cutoff. Idle RSS covers the entire server process at 4,096 connections.

| Build | Saturated k/s | Server µs/update | Server user µs/update | Client µs/update | Send p99 µs | Progress | Paced k/s | Scheduled p99 µs | Idle MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| baseline | 265.53 | 6.93 | 0.62 | 7.46 | 153 | 98.7% | 265.514 | 513150 | 10.42 |
| candidate | 269.70 | 6.82 | 0.58 | 7.36 | 154 | 99.1% | 257.792 | 613400 | 10.65 |
