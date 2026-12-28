// Linux-only diagnostic for the reply side of the WebSocket load generator.
// The ordinary client uses recv. Keep control-message storage on the stack.
#include <errno.h>
#include <poll.h>
#include <stdint.h>
#include <string.h>
#include <sys/socket.h>
#include <time.h>

_Static_assert(sizeof(long) == 8 && sizeof(time_t) == 8, "requires 64-bit Linux");

typedef struct {
    int64_t stamp, before, wall, after;
    int64_t reads;
} clock_sample;

static int64_t ns(struct timespec ts) {
    return (int64_t)ts.tv_sec * 1000000000 + ts.tv_nsec;
}

int enable_clock(int fd) {
    int on = 1;
    return setsockopt(fd, SOL_SOCKET, SO_TIMESTAMPNS, &on, sizeof(on)) ? errno : 0;
}

// Positive control during setup. Wait for a readable socket and leave
// the data there for at least a millisecond before starting the read.
int hold_reply(int fd) {
    struct pollfd p = { .fd = fd, .events = POLLIN };
    int rc;
    do rc = poll(&p, 1, 5000); while (rc < 0 && errno == EINTR);
    if (rc != 1 || !(p.revents & POLLIN)) return rc < 0 ? errno : ETIMEDOUT;
    struct timespec delay = { .tv_nsec = 1000000 };
    while (nanosleep(&delay, &delay)) if (errno != EINTR) return errno;
    return 0;
}

// Consume exactly one response. The single outstanding request rule prevents
// another frame from sharing the read. Retain the last fragment's timestamp.
int receive_clock(int fd, unsigned char *dst, int size, int chunk, clock_sample *sample) {
    if (size <= 0 || chunk <= 0) return EINVAL;
    sample->reads = 0;
    while (size > 0) {
        union {
            struct cmsghdr alignment;
            unsigned char bytes[CMSG_SPACE(sizeof(struct timespec))];
        } control;
        struct iovec buf = { dst, (size_t)(size < chunk ? size : chunk) };
        struct msghdr msg = { .msg_iov = &buf, .msg_iovlen = 1,
            .msg_control = control.bytes, .msg_controllen = sizeof(control.bytes) };
        ssize_t n = recvmsg(fd, &msg, 0);
        if (n < 0 && errno == EINTR) continue;
        if (n < 0) return errno;
        if (!n) return ECONNRESET;
        if (msg.msg_flags & (MSG_TRUNC | MSG_CTRUNC)) return EMSGSIZE;
        struct cmsghdr *header = CMSG_FIRSTHDR(&msg);
        if (!header || header->cmsg_level != SOL_SOCKET || header->cmsg_type != SCM_TIMESTAMPNS ||
            header->cmsg_len != CMSG_LEN(sizeof(struct timespec))) return ENOMSG;
        struct timespec rx;
        memcpy(&rx, CMSG_DATA(header), sizeof(rx));
        sample->stamp = ns(rx);
        sample->reads++;
        dst += n;
        size -= (int)n;
    }
    // The wall clock read happened at some monotonic instant in [a,b].
    // Never subtract an unconverted socket timestamp from a Stopwatch tick.
    struct timespec a, r, b;
    if (clock_gettime(CLOCK_MONOTONIC, &a) || clock_gettime(CLOCK_REALTIME, &r) ||
        clock_gettime(CLOCK_MONOTONIC, &b)) return errno;
    sample->before = ns(a);
    sample->wall = ns(r);
    sample->after = ns(b);
    return 0;
}
