// Linux loopback benchmark. A single acceptor assigns fds round robin to libuv loops.
#define _GNU_SOURCE
#include <arpa/inet.h>
#include <endian.h>
#include <openssl/evp.h>
#include <openssl/sha.h>
#include <poll.h>
#include <pthread.h>
#include <signal.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <unistd.h>
#include <uv.h>
#ifdef MATCHED
#include "../matched/wire.h"
static uint64_t timeout_ms;
#endif

enum { HTTP, CACHE, WS };
static int work;
static unsigned char *records;
static size_t bytes;

typedef struct client {
    uv_tcp_t tcp;
    uv_write_t write;
    struct client *next;
    int fd, closing;
#ifdef MATCHED
    wire_state wire;
    uv_timer_t *timer;
    uint64_t due;
#else
    int upgraded;
    uint64_t seq, total;
#endif
    size_t used;
    unsigned char input[512], output[];
} client;

typedef struct {
    uv_loop_t loop;
    uv_async_t ready;
    pthread_mutex_t mutex;
    pthread_t thread;
    client *first, *last;
} worker;

static void check(int code) {
    if (code < 0) { fprintf(stderr, "libuv %s\n", uv_strerror(code)); exit(1); }
}

static void release(uv_handle_t *h) { free(h); }
static void finish(client *c) {
    if (uv_is_closing((uv_handle_t *)&c->tcp)) return;
#ifdef MATCHED
    if (c->timer) uv_close((uv_handle_t *)c->timer, release);
#endif
    uv_close((uv_handle_t *)&c->tcp, release);
}
static void process(client *c, int stopped);

static void alloc_cb(uv_handle_t *h, size_t suggested, uv_buf_t *b) {
    (void)suggested;
    client *c = (client *)h;
    *b = uv_buf_init((char *)c->input + c->used, sizeof c->input - c->used);
}

static void read_cb(uv_stream_t *s, ssize_t n, const uv_buf_t *b) {
    (void)b;
    client *c = (client *)s;
    if (n < 0) { finish(c); return; }
    c->used += n;
    process(c, 0);
}

static void sent(uv_write_t *w, int status) {
    client *c = (client *)w->handle;
    // An idle deadline can close TCP with a write still outstanding.
    if (uv_is_closing((uv_handle_t *)&c->tcp)) return;
    if (status < 0 || c->closing) { finish(c); return; }
    process(c, 1);
}

#ifdef MATCHED
static void expire(uv_timer_t *timer) {
    client *c = timer->data;
    uint64_t now = uv_hrtime();
    if (now >= c->due) { finish(c); return; }
    check(uv_timer_start(timer, expire, (c->due - now + 999999) / 1000000, 0));
}

static int encode(client *c, size_t *consumed, unsigned char **out) {
    wire_state *s = &c->wire;
    wire_step(s, work, c->input, c->used, c->output, records);
    if (s->flags & WIRE_INVALID) return -1;
    if ((s->flags & WIRE_RESET) && timeout_ms) {
        // Update the logical deadline and recheck on the previous wake.
        c->due = uv_hrtime() + timeout_ms * 1000000;
        if (!c->timer) {
            c->timer = malloc(sizeof *c->timer);
            if (!c->timer) return -1;
            check(uv_timer_init(c->tcp.loop, c->timer));
            c->timer->data = c;
            check(uv_timer_start(c->timer, expire, timeout_ms, 0));
        }
    }
    c->closing = (s->flags & WIRE_CLOSE) != 0;
    *out = (s->flags & WIRE_FILE) ? records : c->output;
    *consumed = s->consumed;
    return s->bytes;
}
#else
static int encode(client *c, size_t *consumed, unsigned char **out) {
    unsigned char *in = c->input, *p = c->output;
    size_t n = c->used;
    *out = p;
    if (work == CACHE) {
        size_t count = n / 22;
        if (count > 16) count = 16;
        for (size_t i = 0; i < count; i++, in += 22) {
            if (memcmp(in, "*2\r\n$3\r\nGET\r\n$3\r\n", 17) || memcmp(in + 20, "\r\n", 2)) return -1;
            unsigned index = 0;
            for (int k = 17; k < 20; k++) {
                unsigned digit = in[k] - '0';
                if (digit > 9) return -1;
                index = index * 10 + digit;
            }
            memcpy(p + 71*i, records + 71*index, 71);
        }
        *consumed = count * 22;
        return count * 71;
    }
    if (work == HTTP || !c->upgraded) {
        unsigned char *end = memmem(in, n, "\r\n\r\n", 4);
        if (!end) return 0;
        *consumed = end + 4 - in;
        if (work == HTTP) {
            if (*consumed < 22 || memcmp(in, "GET /object HTTP/1.1\r\n", 22)) return -1;
            *out = records;
            return bytes;
        }
        const char key[] = "Sec-WebSocket-Key: ";
        unsigned char *field = memmem(in, *consumed, key, sizeof key - 1);
        if (!field || (size_t)(end - field) < sizeof key - 1 + 24) return -1;
        unsigned char material[60], hash[20], b64[29];
        memcpy(material, field + sizeof key - 1, 24);
        memcpy(material + 24, "258EAFA5-E914-47DA-95CA-C5AB0DC85B11", 36);
        SHA1(material, 60, hash);
        EVP_EncodeBlock(b64, hash, 20);
        c->upgraded = 1;
        return snprintf((char *)p, 160, "HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: %s\r\n\r\n", b64);
    }
    if (n < 6) return 0;
    if (in[0] == 0x88 && in[1] == 0x80) {
        c->closing = 1;
        p[0] = 0x88; p[1] = 0;
        *consumed = 6;
        return 2;
    }
    if (in[0] != 0x82 || in[1] != 0x90) return -1;
    if (n < 22) return 0;
    p[0] = 0x82; p[1] = 16;
    for (int i = 0; i < 16; i++) p[2+i] = in[6+i] ^ in[2+(i&3)];
    uint64_t a, b;
    memcpy(&a, p+2, 8);
    memcpy(&b, p+10, 8);
    if (be64toh(a) != ++c->seq) return -1;
    c->total += be64toh(b);
    b = htobe64(c->total);
    memcpy(p+10, &b, 8);
    *consumed = 22;
    return 18;
}

#endif

static void process(client *c, int stopped) {
    uv_stream_t *s = (uv_stream_t *)&c->tcp;
    while (c->used) {
        size_t used = 0;
        unsigned char *data;
        int len = encode(c, &used, &data);
        if (len < 0 || (!len && c->used == sizeof c->input)) { finish(c); return; }
        if (!len) break;
        c->used -= used;
        if (c->used) memmove(c->input, c->input + used, c->used);
        uv_buf_t buf = uv_buf_init((char *)data, len);
        int n = uv_try_write(s, &buf, 1);
        if (n == UV_EAGAIN) n = 0;
        if (n < 0) { finish(c); return; }
        if (n != len) {
            if (!stopped) check(uv_read_stop(s));
            buf = uv_buf_init((char *)data + n, len - n);
            if (uv_write(&c->write, s, &buf, 1, sent) < 0) finish(c);
            return;
        }
        if (c->closing) { finish(c); return; }
    }
    if (stopped) check(uv_read_start(s, alloc_cb, read_cb));
}

static void admitted(uv_async_t *a) {
    worker *w = a->data;
    pthread_mutex_lock(&w->mutex);
    client *c = w->first;
    w->first = w->last = NULL;
    pthread_mutex_unlock(&w->mutex);
    while (c) {
        client *next = c->next;
        check(uv_tcp_init(&w->loop, &c->tcp));
        check(uv_tcp_open(&c->tcp, c->fd));
        check(uv_tcp_nodelay(&c->tcp, 1));
        check(uv_read_start((uv_stream_t *)&c->tcp, alloc_cb, read_cb));
        c = next;
    }
}

static void *event_loop(void *arg) {
    uv_run(arg, UV_RUN_DEFAULT);
    return NULL;
}

int main(int argc, char **argv) {
#ifdef MATCHED
    if (argc != 5 || atoi(argv[2]) < 1 || atoi(argv[4]) < 0) return 1;
    timeout_ms = atoi(argv[4]);
#else
    if (argc != 4 || atoi(argv[2]) < 1) return 1;
#endif
    signal(SIGPIPE, SIG_IGN);
    int count = atoi(argv[2]);
    work = !strcmp(argv[1], "http") ? HTTP : !strcmp(argv[1], "redis") ? CACHE : WS;
    if (work != WS) {
        char *path;
        if (asprintf(&path, "%s/%s.bin", argv[3], argv[1]) < 0) return 1;
        FILE *f = fopen(path, "rb");
        free(path);
        bytes = work == HTTP ? 1048660 : 71000;
        records = malloc(bytes);
        if (!f || !records || fread(records, 1, bytes, f) != bytes) return 1;
        fclose(f);
    }
    worker *workers = calloc(count, sizeof(worker));
    if (!workers) return 1;
    for (int i = 0; i < count; i++) {
        worker *w = &workers[i];
        check(uv_loop_init(&w->loop));
        check(uv_async_init(&w->loop, &w->ready, admitted));
        w->ready.data = w;
        if (pthread_mutex_init(&w->mutex, NULL) || pthread_create(&w->thread, NULL, event_loop, &w->loop)) return 1;
    }
    int s = socket(AF_INET, SOCK_STREAM, 0);
    struct sockaddr_in addr = {.sin_family = AF_INET, .sin_addr.s_addr = htonl(INADDR_LOOPBACK)};
    socklen_t len = sizeof addr;
    if (bind(s, (void *)&addr, len) || listen(s, 512) || getsockname(s, (void *)&addr, &len)) return 1;
    printf("%d\n", ntohs(addr.sin_port));
    fflush(stdout);
    struct pollfd p[] = {{s, POLLIN, 0}, {0, POLLIN, 0}};
    unsigned index = 0;
    while (poll(p, 2, -1) > 0 && !p[1].revents) {
        int fd = accept(s, NULL, NULL);
        if (fd < 0) return 1;
        worker *w = &workers[index++ % count];
        client *c = calloc(1, sizeof(client) + (work == CACHE ? 16*71 : 160));
        if (!c) return 1;
        c->fd = fd;
        pthread_mutex_lock(&w->mutex);
        if (w->last) w->last->next = c;
        else w->first = c;
        w->last = c;
        pthread_mutex_unlock(&w->mutex);
        check(uv_async_send(&w->ready));
    }
    return 0;
}
