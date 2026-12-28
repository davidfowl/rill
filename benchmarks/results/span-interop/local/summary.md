# Socket interop with the optimizing JIT

[Pointer source](https://github.com/davidfowl/rill/commit/2f97073cd6f8190096075e3c3e3565e3fc821874) · [Span source](https://github.com/davidfowl/rill/commit/4f8e9fda2f0b74e3c88a183c4e967c9c340cb1b8) · [Builds](manifest.txt) · [Raw timings](calls.csv)

Each process pins both loopback endpoints to CPU 4. Eight alternating pairs use Server GC and disabled tiering. All measurement intervals recorded zero managed bytes on the calling thread. Each complete exchange verifies 22 request bytes and 18 reply bytes.

| Operation | Pointer ns | Span ns | Faster with span |
|---|---:|---:|---:|
| Empty receive | 113.25 | 107.79 | 7/8 |
| Empty send | 116.11 | 110.68 | 6/8 |
| Peek | 168.47 | 159.40 | 4/8 |
| Verified TCP exchange | 3813.08 | 3473.69 | 4/8 |

Assembly comes from separate untimed processes. The code sizes below cover the managed Write wrapper only.

- [pointer](pointer.asm) 125 bytes
- [span](span.asm) 74 bytes
