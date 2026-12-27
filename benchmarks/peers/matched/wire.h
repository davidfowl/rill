#pragma once
#include <stdint.h>

// One benchmark-only ABI for the matched servers. No ownership transfers.
enum { WIRE_HTTP, WIRE_REDIS, WIRE_WS };
enum { WIRE_INVALID = 1, WIRE_FILE = 2, WIRE_RESET = 4, WIRE_CLOSE = 8 };
typedef struct {
    uint64_t sequence;
    int64_t total;
    uint32_t upgraded, consumed, bytes, flags;
} wire_state;

// Input <=512 bytes. Output capacity 1136 (Redis) or 160 (HTTP and WS).
// Immutable fixture is http.bin or redis.bin for those workloads. One
// complete message or batch per call, consumed == 0 means need input.
#ifdef __cplusplus
extern "C"
#endif
void wire_step(wire_state *s, uint32_t work, const unsigned char *input,
               uint32_t size, unsigned char *output, const unsigned char *fixture);
