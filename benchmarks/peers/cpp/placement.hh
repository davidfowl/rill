#pragma once
#include <charconv>
#include <latch>
#include <poll.h>
#include <sched.h>

// Linux diagnostic. Each worker takes ownership of descriptors sent as
// integers through an in-process datagram socket. No payload takes this path.
static void pin(int cpu) {
    cpu_set_t allowed, target;
    check(sched_getaffinity(0, sizeof(allowed), &allowed));
    if (cpu < 0 || cpu >= CPU_SETSIZE || !CPU_ISSET(cpu, &allowed)) std::abort();
    CPU_ZERO(&target);
    CPU_SET(cpu, &target);
    check(sched_setaffinity(0, sizeof(target), &target));
    check(sched_getaffinity(0, sizeof(allowed), &allowed));
    if (!CPU_EQUAL(&allowed, &target)) std::abort();
}

static int receive_fd(int inbox) {
    int fd;
    int n = recv(inbox, &fd, sizeof(fd), MSG_DONTWAIT);
    if (n < 0) return -1;
    if (n != sizeof(fd)) std::abort();
    return fd;
}

static void distribute(int listener, int port, int workers, std::string_view list) {
    if (workers <= 0) std::abort();
    std::vector<int> cpus, outbox;
    std::vector<std::thread> loops;
    std::latch ready(workers);
    for (int i = 0; i < workers; ++i) {
        auto pos = list.find(',');
        auto part = list.substr(0, pos);
        int cpu;
        auto end = part.data() + part.size();
        auto parsed = std::from_chars(part.data(), end, cpu);
        if (parsed.ec != std::errc{} || parsed.ptr != end ||
            (pos == list.npos) != (i == workers-1) ||
            std::find(cpus.begin(), cpus.end(), cpu) != cpus.end()) std::abort();
        cpus.push_back(cpu);
        if (pos != list.npos) list.remove_prefix(pos + 1);
        int pair[2];
        check(socketpair(AF_UNIX, SOCK_DGRAM | SOCK_CLOEXEC, 0, pair));
        outbox.push_back(pair[0]);
        loops.emplace_back([cpu, inbox=pair[1], &ready] {
            pin(cpu);
            ready.count_down();
            loop(inbox, true);
        });
    }
    ready.wait();
    std::cout << port << std::endl;
    int next = 0;
    pollfd fds[2]{{STDIN_FILENO, POLLIN, 0}, {listener, POLLIN, 0}};
    for (;;) {
        int n = poll(fds, 2, -1);
        if (n < 0 && errno == EINTR) continue;
        check(n);
        if (fds[0].revents) break;
        int fd = accept4(listener, nullptr, nullptr, SOCK_NONBLOCK | SOCK_CLOEXEC);
        if (fd < 0 && (errno == EINTR || errno == EAGAIN)) continue;
        check(fd);
        do { n = send(outbox[next], &fd, sizeof(fd), MSG_NOSIGNAL); } while (n < 0 && errno == EINTR);
        if (check(n) != sizeof(fd)) std::abort();
        next = (next + 1) % workers;
    }
    close(listener);
    stop = true;
    for (auto& t : loops) t.join();
    for (int fd : outbox) close(fd);
}
