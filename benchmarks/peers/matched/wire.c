// Restricted loopback wire formats, shared as one dynamic library.
// The benchmark only accepts the exact requests sent by its clients.
#include "wire.h"
#include <endian.h>
#ifdef WIRE_NETTLE
#include <nettle/base64.h>
#include <nettle/sha1.h>
#else
#include <openssl/evp.h>
#include <openssl/sha.h>
#endif
#include <stdio.h>
#include <string.h>
#ifdef WIRE_TIMESTAMPS
#include "arrival.h"
#endif

_Static_assert(sizeof(wire_state) == 32, "incompatible state layout");

// The same restricted RFC 6455 request grammar for either provider. A
// 16-byte nonce has 22 alphabet characters followed by two padding bytes.
static int valid_key(const unsigned char *key) {
    for (int i = 0; i < 21; ++i) {
        unsigned char c = key[i];
        if ((c < 'a' || c > 'z') && (c < 'A' || c > 'Z') && (c < '0' || c > '9') &&
            c != '+' && c != '/') return 0;
    }
    return (key[21] == 'A' || key[21] == 'Q' || key[21] == 'g' || key[21] == 'w') &&
           key[22] == '=' && key[23] == '=';
}

static void upgrade(wire_state *s, const unsigned char *in, uint32_t len, unsigned char *out) {
    static const char prefix[] = "GET /state HTTP/1.1\r\nHost: localhost\r\nUpgrade: websocket\r\n"
        "Connection: Upgrade\r\nSec-WebSocket-Key: ";
    static const char suffix[] = "\r\nSec-WebSocket-Version: 13\r\n\r\n";
    enum { start = sizeof(prefix)-1, end = start + 24, size = end + sizeof(suffix)-1 };
    if (len < size) return;
    unsigned char material[60], hash[20], b64[29];
    if (memcmp(in, prefix, start) || memcmp(in + end, suffix, sizeof(suffix)-1) ||
        !valid_key(in + start)) {
        s->flags = WIRE_INVALID;
        return;
    }
    memcpy(material, in+start, 24);
    memcpy(material+24, "258EAFA5-E914-47DA-95CA-C5AB0DC85B11", 36);
#ifdef WIRE_NETTLE
    struct sha1_ctx ctx;
    sha1_init(&ctx);
    sha1_update(&ctx, sizeof(material), material);
    sha1_digest(&ctx, sizeof(hash), hash);
    base64_encode_raw((char *)b64, sizeof(hash), hash);
    b64[28] = 0;
#else
    if (!SHA1(material, sizeof(material), hash) || EVP_EncodeBlock(b64, hash, 20) != 28) {
        s->flags = WIRE_INVALID;
        return;
    }
#endif
    s->bytes = snprintf((char *)out, 160, "HTTP/1.1 101 Switching Protocols\r\n"
        "Upgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: %s\r\n\r\n", b64);
    s->consumed = size;
    s->upgraded = 1;
#ifdef WIRE_TIMESTAMPS
    // The diagnostic driver completes each upgrade before opening the next.
    s->upgraded = admission();
#endif
    s->flags = WIRE_RESET;
}

void wire_step(wire_state *s, uint32_t work, const unsigned char *in, uint32_t len,
               unsigned char *out, const unsigned char *fixture) {
    s->bytes = s->consumed = s->flags = 0;
    if (work == WIRE_HTTP) {
        static const char object[] = "GET /object HTTP/1.1\r\nHost: localhost\r\n\r\n";
        static const char probe[] = "GET /probe HTTP/1.1\r\nHost: localhost\r\n\r\n";
        static const char ok[] = "HTTP/1.1 200 OK\r\nContent-Length: 2\r\n\r\nok";
        if (len >= sizeof(probe)-1 && !memcmp(in, probe, sizeof(probe)-1)) {
            memcpy(out, ok, sizeof(ok)-1);
            s->bytes = sizeof(ok)-1;
            s->consumed = sizeof(probe)-1;
        } else if (len >= sizeof(object)-1) {
            if (memcmp(in, object, sizeof(object)-1)) goto invalid;
            s->flags = WIRE_FILE;
            s->bytes = 1048660;
            s->consumed = sizeof(object)-1;
        }
        return;
    }
    if (work == WIRE_REDIS) {
        // Exactly 16 commands constitute a batch even if TCP fragments it.
        if (len < 16*22) return;
        for (int i = 0; i < 16; ++i, in += 22) {
            if (memcmp(in, "*2\r\n$3\r\nGET\r\n$3\r\n", 17) || memcmp(in+20, "\r\n", 2)) goto invalid;
            int key = 0;
            for (int j = 17; j < 20; ++j) {
                if (in[j] < '0' || in[j] > '9') goto invalid;
                key = key*10 + in[j]-'0';
            }
            memcpy(out+71*i, fixture+71*key, 71);
        }
        s->bytes = 16*71;
        s->consumed = 16*22;
        return;
    }
    if (work != WIRE_WS) goto invalid;
    if (!s->upgraded) { upgrade(s, in, len, out); return; }
    if (len < 6) return;
    if (in[0] == 0x88 && in[1] == 0x80) {
        out[0] = 0x88; out[1] = 0;
        s->flags = WIRE_CLOSE;
        s->consumed = 6; s->bytes = 2;
        return;
    }
    if (in[0] != 0x82 || in[1] != 0x90) goto invalid;
    if (len < 22) return;
#ifdef WIRE_TIMESTAMPS
    uint64_t arrived = sample_clock();
#endif
    out[0] = 0x82; out[1] = 16;
    for (int i = 0; i < 16; ++i) out[i+2] = in[i+6] ^ in[2+(i&3)];
    uint64_t seq, delta;
    memcpy(&seq, out+2, 8);
    memcpy(&delta, out+10, 8);
    if (be64toh(seq) != ++s->sequence ||
        __builtin_add_overflow(s->total, (int64_t)be64toh(delta), &s->total)) goto invalid;
    uint64_t total = htobe64((uint64_t)s->total);
#ifdef WIRE_TIMESTAMPS
    record_arrival(s, arrived);
#endif
    memcpy(out+10, &total, 8);
    s->consumed = 22; s->bytes = 18;
    s->flags = WIRE_RESET;
    return;
invalid:
    s->flags = WIRE_INVALID;
}
