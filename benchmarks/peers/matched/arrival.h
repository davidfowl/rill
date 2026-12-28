// Linux loopback diagnostic only. Keep the TCP frames and wire_state ABI
// identical. During a run, at most one update per session is in flight.
#include <fcntl.h>
#include <stdatomic.h>
#include <stdlib.h>
#include <sys/mman.h>
#include <sys/stat.h>
#include <time.h>
#include <unistd.h>

typedef struct {
    _Atomic uint64_t sequence;
    uint64_t arrived;
    uint64_t pad[6];
} arrival;
_Static_assert(sizeof(arrival) == 64, "unexpected timestamp stride");
static arrival *records;
static uint32_t capacity;
static _Atomic uint32_t admitted;

__attribute__((constructor)) static void map_records(void) {
    const char *path = getenv("RILL_ARRIVALS");
    if (!path) abort();
    int fd = open(path, O_RDWR | O_CLOEXEC | O_NOFOLLOW);
    struct stat info;
    if (fd < 0 || fstat(fd, &info) || !S_ISREG(info.st_mode) || info.st_uid != geteuid() ||
        info.st_size <= 0 || info.st_size > 4096 * 64 || info.st_size % 64) abort();
    records = mmap(NULL, info.st_size, PROT_READ | PROT_WRITE, MAP_SHARED, fd, 0);
    close(fd);
    if (records == MAP_FAILED) abort();
    capacity = info.st_size / 64;
}

static uint32_t admission(void) {
    uint32_t id = atomic_fetch_add_explicit(&admitted, 1, memory_order_relaxed);
    if (id >= capacity) abort();
    return id + 1;
}

static uint64_t sample_clock(void) {
    struct timespec now;
    if (clock_gettime(CLOCK_MONOTONIC, &now)) abort();
    return (uint64_t)now.tv_sec * 1000000000 + now.tv_nsec;
}

static void record_arrival(const wire_state *s, uint64_t arrived) {
    uint32_t id = s->upgraded - 1;
    // The first update on each session sets its original admission index.
    if (id >= capacity || (s->sequence == 1 && s->total != id)) abort();
    records[id].arrived = arrived;
    atomic_store_explicit(&records[id].sequence, s->sequence, memory_order_release);
}
