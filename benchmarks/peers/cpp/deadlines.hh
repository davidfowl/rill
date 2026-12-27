#pragma once
#include <algorithm>
#include <chrono>
#include <cstdlib>
#include <iostream>
#include <vector>
#include <seastar/core/timer-set.hh>

// The comparison instantiates Seastar's unmodified header-only timer_set.
// Its assertion hook normally lives in the full reactor library.
namespace seastar::internal {
[[noreturn]] void assert_fail(const char* msg, const char* file, int line, const char*) {
    std::cerr << file << ':' << line << " assertion failed " << msg << '\n';
    std::abort();
}
}

using Clock = std::chrono::steady_clock;
using namespace std::chrono_literals;

struct Deadline {
    using time_point = Clock::time_point;
    using duration = Clock::duration;
    boost::intrusive::list_member_hook<> link;
    time_point due;
    time_point get_timeout() const { return due; }
    // Each owner unlinks every entry before destroying its index.
    void cancel() { std::abort(); }
};
using Index = seastar::timer_set<Deadline, &Deadline::link>;

static void refresh(Index& timers, Deadline& item, Clock::time_point due) {
    if (item.link.is_linked()) timers.remove(item);
    item.due = due;
    timers.insert(item);
}

static void measure(int n, int rounds, int run) {
    std::vector<Deadline> entries(n);
    Index timers;
    auto start = Clock::time_point(300s);
    for (int i = 0; i < n; ++i) refresh(timers, entries[i], start + i * 1us);
    auto before = Clock::now();
    for (int r = 1; r <= rounds; ++r)
        for (int i = 0; i < n; ++i)
            if (i % 1024 != 0) refresh(timers, entries[i], start + (r * n + i) * 1us);
    auto after = Clock::now();
    auto expired = timers.expire(start + (n - 1) * 1us);
    int count = 0;
    while (!expired.empty()) {
        if (&expired.front() != &entries.at(count++ * 1024)) std::abort();
        expired.pop_front();
    }
    auto drained = Clock::now();
    for (auto& item : entries) if (item.link.is_linked()) timers.remove(item);
    auto done = Clock::now();
    if (count != n / 1024 || !timers.empty()) std::abort();
    auto ops = (n - count) * rounds;
    auto ns = [](Clock::duration d) { return std::chrono::duration<double,std::nano>(d).count(); };
    std::cout << "seastar," << run << ',' << n << ',' << ops << ',' << count << ','
              << ns(after - before) / ops << ',' << ns(drained - after) / 1000 << ','
              << ns(done - drained) / (n - count) << ",," << sizeof(Deadline) << '\n';
}
