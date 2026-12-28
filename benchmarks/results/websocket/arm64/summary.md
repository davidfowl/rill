# C# WebSocket counter comparison

Four rounds with alternating order, two server workers and two client senders on separate CPU pairs. Each number is a median. Saturation measures from dispatch, including masking and verification. The separate 300K/s trial measures from scheduled arrival and counts verified replies before the four-second cutoff. Idle RSS covers the entire server process at 4,096 connections.

| Build | Saturated k/s | Server µs/update | Server user µs/update | Client µs/update | Send p99 µs | Progress | Paced k/s | Scheduled p99 µs | Idle MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| baseline | 199.36 | 7.81 | 0.76 | 9.96 | 204 | 97.7% | 222.128 | 1367000 | 8.55 |
| candidate | 199.96 | 7.82 | 0.72 | 9.91 | 202 | 97.8% | 237.725 | 1057650 | 8.69 |
