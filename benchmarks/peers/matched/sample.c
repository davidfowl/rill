// Linux diagnostics, linked only into the profiling copy of librill_wire.
// Sample the interrupted PC on the process user-CPU clock. Symbolization,
// file access and aggregation happen after the measured worker threads exit.
#define _GNU_SOURCE
#include <dlfcn.h>
#include <elf.h>
#include <errno.h>
#include <inttypes.h>
#include <signal.h>
#include <stdatomic.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <sys/time.h>
#include <time.h>
#include <ucontext.h>

_Static_assert(ATOMIC_INT_LOCK_FREE == 2, "signal handler requires lock-free atomics");
struct sample {
    _Atomic uint64_t ns;
    _Atomic uintptr_t pc;
};
_Static_assert(ATOMIC_LONG_LOCK_FREE == 2 && ATOMIC_POINTER_LOCK_FREE == 2,
               "signal handler requires lock-free sample storage");
enum { capacity = 65536 };
static struct sample records[capacity];
static _Atomic unsigned count;
static int active;

static void record(int signal_number, siginfo_t *info, void *ctx) {
    (void)signal_number;
    (void)info;
    int saved = errno;
    ucontext_t *u = ctx;
    struct timespec ts;
    unsigned n = atomic_fetch_add_explicit(&count, 1, memory_order_relaxed);
    if (n < capacity && clock_gettime(CLOCK_MONOTONIC, &ts) == 0) {
#if defined(__x86_64__)
        uintptr_t pc = u->uc_mcontext.gregs[REG_RIP];
#elif defined(__aarch64__)
        uintptr_t pc = u->uc_mcontext.pc;
#else
#error Unsupported profiling architecture
#endif
        uint64_t ns = (uint64_t)ts.tv_sec * 1000000000 + ts.tv_nsec;
        atomic_store_explicit(&records[n].pc, pc, memory_order_relaxed);
        atomic_store_explicit(&records[n].ns, ns, memory_order_release);
    }
    errno = saved;
}

__attribute__((constructor)) static void begin(void) {
    const char *value = getenv("RILL_LEAF_US");
    if (!value) return;
    int us = atoi(value);
    struct sigaction previous;
    struct itimerval old_timer;
    if (us < 1000 || us > 10000 || sigaction(SIGVTALRM, NULL, &previous) ||
        previous.sa_handler != SIG_DFL || getitimer(ITIMER_VIRTUAL, &old_timer) ||
        old_timer.it_value.tv_sec || old_timer.it_value.tv_usec) {
        fprintf(stderr, "Cannot reserve user CPU sampler\n");
        abort();
    }
    struct sigaction action = { .sa_sigaction = record, .sa_flags = SA_SIGINFO | SA_RESTART };
    sigemptyset(&action.sa_mask);
    struct itimerval timer = { .it_interval = {0, us}, .it_value = {0, us} };
    if (sigaction(SIGVTALRM, &action, NULL) || setitimer(ITIMER_VIRTUAL, &timer, NULL)) abort();
    active = 1;
}

__attribute__((destructor)) static void end(void) {
    if (!active) return;
    struct itimerval zero = {0};
    if (setitimer(ITIMER_VIRTUAL, &zero, NULL) || signal(SIGVTALRM, SIG_IGN) == SIG_ERR) abort();
    unsigned n = atomic_load(&count);
    if (!n || n > capacity) abort();
    for (unsigned i = 0; i < n; ++i) {
        Dl_info details;
        uint64_t ns = atomic_load_explicit(&records[i].ns, memory_order_acquire);
        if (!ns) abort(); // Reject a partial record at shutdown.
        uintptr_t pc = atomic_load_explicit(&records[i].pc, memory_order_relaxed);
        if (!dladdr((void*)pc, &details)) {
            fprintf(stderr, "PC %" PRIu64 " unknown 0 unknown\n", ns);
            continue;
        }
        const Elf64_Ehdr *elf = details.dli_fbase;
        uintptr_t offset = elf->e_type == ET_DYN ? pc - (uintptr_t)elf : pc;
        const char *slash = strrchr(details.dli_fname, '/');
        fprintf(stderr, "PC %" PRIu64 " %s %" PRIxPTR " %s\n", ns,
                slash ? slash + 1 : details.dli_fname, offset, details.dli_sname ? details.dli_sname : "unknown");
    }
}
