// A small Linux epoll server with one listener and one timer_set per thread.
// Only the timer container is from Seastar. Benchmark wire formats only.
#include "deadlines.hh"
#ifdef MATCHED
#include "../matched/wire.h"
#endif
#include <arpa/inet.h>
#include <atomic>
#include <cstring>
#include <fstream>
#include <netinet/tcp.h>
#include <openssl/evp.h>
#include <openssl/sha.h>
#include <string_view>
#include <sys/epoll.h>
#include <thread>
#include <unistd.h>
#include <unordered_map>
#include <memory>

using namespace std::literals;
enum Work { HTTP, CACHE, WS };
static Work work;
static std::vector<unsigned char> fixture;
static std::atomic<bool> stop;
static int idle_ms;

static int check(int n) {
    if (n < 0) { perror("epoll peer"); std::abort(); }
    return n;
}

struct Client : Deadline {
    int fd;
    bool closing = false, writing = false;
#ifdef MATCHED
    wire_state state{};
#else
    bool upgraded = false;
    uint64_t seq = 0, total = 0;
#endif
    size_t used = 0, remaining = 0;
    const unsigned char* pending = nullptr;
    unsigned char input[512];
    unsigned char output[160];
    std::unique_ptr<unsigned char[]> cache;
    explicit Client(int socket) : fd(socket) {
        if (work == CACHE) cache.reset(new unsigned char[16 * 71]);
    }
    ~Client() { close(fd); }

    // Zero means incomplete. Positive results consume a complete request.
    int parse(Index& timers) {
#ifdef MATCHED
        auto* out = work == CACHE ? cache.get() : output;
        wire_step(&state, work, input, used, out, fixture.data());
        if (state.flags & WIRE_INVALID) return -1;
        if (!state.consumed) return 0;
        pending = (state.flags & WIRE_FILE) ? fixture.data() : out;
        remaining = state.bytes;
        closing = state.flags & WIRE_CLOSE;
        if (idle_ms && (state.flags & WIRE_RESET))
            refresh(timers, *this, Clock::now() + std::chrono::milliseconds(idle_ms));
        return state.consumed;
#else
        std::string_view data(reinterpret_cast<char*>(input), used);
        pending = output;
        if (work == CACHE) {
            size_t count = std::min<size_t>(16, used / 22);
            for (size_t i = 0; i < count; ++i, data.remove_prefix(22)) {
                if (!data.starts_with("*2\r\n$3\r\nGET\r\n$3\r\n") || data.substr(20,2) != "\r\n") return -1;
                int key = 0;
                for (int k = 17; k != 20; ++k) {
                    if (data[k] < '0' || data[k] > '9') return -1;
                    key = key * 10 + data[k] - '0';
                }
                memcpy(cache.get() + i * 71, fixture.data() + key * 71, 71);
            }
            pending = cache.get();
            remaining = count * 71;
            return count * 22;
        }
        if (work == HTTP || !upgraded) {
            auto end = data.find("\r\n\r\n");
            if (end == data.npos) return 0;
            if (work == HTTP) {
                if (data.starts_with("GET /object HTTP/1.1\r\n")) {
                    pending = fixture.data();
                    remaining = fixture.size();
                } else if (data.starts_with("GET /probe HTTP/1.1\r\n")) {
                    static constexpr auto ok = "HTTP/1.1 200 OK\r\nContent-Length: 2\r\n\r\nok"sv;
                    pending = reinterpret_cast<const unsigned char*>(ok.data());
                    remaining = ok.size();
                } else return -1;
            } else {
                auto field = "Sec-WebSocket-Key: "sv;
                auto k = data.find(field);
                if (k == data.npos || k + field.size() + 24 > end) return -1;
                unsigned char material[60], hash[20], b64[29];
                memcpy(material, input + k + field.size(), 24);
                memcpy(material + 24, "258EAFA5-E914-47DA-95CA-C5AB0DC85B11", 36);
                SHA1(material, 60, hash);
                EVP_EncodeBlock(b64, hash, 20);
                remaining = snprintf(reinterpret_cast<char*>(output), sizeof(output),
                    "HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: %s\r\n\r\n", b64);
                upgraded = true;
                if (idle_ms) refresh(timers, *this, Clock::now() + std::chrono::milliseconds(idle_ms));
            }
            return end + 4;
        }
        if (used < 6) return 0;
        if (input[0] == 0x88 && input[1] == 0x80) {
            closing = true;
            output[0] = 0x88; output[1] = 0; remaining = 2;
            return 6;
        }
        if (input[0] != 0x82 || input[1] != 0x90) return -1;
        if (used < 22) return 0;
        output[0] = 0x82; output[1] = 16;
        for (int i = 0; i < 16; ++i) output[i+2] = input[i+6] ^ input[2+(i&3)];
        uint64_t a, b;
        memcpy(&a, output+2, 8); memcpy(&b, output+10, 8);
        if (be64toh(a) != ++seq) return -1;
        total += be64toh(b);
        b = htobe64(total);
        memcpy(output+10, &b, 8);
        remaining = 18;
        if (idle_ms) refresh(timers, *this, Clock::now() + std::chrono::milliseconds(idle_ms));
        return 22;
#endif
    }

    bool service(int ep, Index& timers) {
        bool read = false;
        for (;;) {
            if (remaining) {
                auto n = send(fd, pending, remaining, MSG_NOSIGNAL);
                if (n < 0 && errno == EINTR) continue;
                if (n < 0 && errno == EAGAIN) break;
                if (n <= 0) return false;
                remaining -= n;
                pending += n;
                if (remaining) continue;
                if (closing) return false;
            }
            if (used) {
                int n = parse(timers);
                if (n < 0) return false;
                if (n) {
                    used -= n;
                    if (used) memmove(input, input+n, used);
                    continue;
                }
            }
            if (read) break;
            auto n = recv(fd, input+used, sizeof(input)-used, 0);
            if (n < 0 && errno == EINTR) continue;
            if (n < 0 && errno == EAGAIN) break;
            if (n <= 0) return false;
            used += n;
            read = true;
        }
        if (writing != (remaining != 0)) {
            writing = !writing;
            epoll_event ev{};
            ev.events = writing ? EPOLLOUT : EPOLLIN;
            ev.data.ptr = this;
            check(epoll_ctl(ep, EPOLL_CTL_MOD, fd, &ev));
        }
        return true;
    }
};

static void loop(int listener, bool mailbox);
#ifdef MATCHED
#include "placement.hh"
#endif

static void loop(int listener, [[maybe_unused]] bool mailbox) {
    int ep = check(epoll_create1(EPOLL_CLOEXEC));
    epoll_event ev{}, batch[64];
    ev.events = EPOLLIN;
    check(epoll_ctl(ep, EPOLL_CTL_ADD, listener, &ev));
    Index timers;
    std::unordered_map<int,std::unique_ptr<Client>> live;
    while (!stop.load(std::memory_order_relaxed)) {
        int timeout = 25;
        if (!timers.empty()) {
            auto now = Clock::now();
            if (timers.get_next_timeout() <= now) {
                auto expired = timers.expire(now);
                while (!expired.empty()) {
                    int fd = static_cast<Client&>(expired.front()).fd;
                    expired.pop_front();
                    live.erase(fd);
                }
            }
            if (!timers.empty())
                timeout = std::clamp<long>(std::chrono::ceil<std::chrono::milliseconds>(
                    timers.get_next_timeout() - now).count(), 0, 25);
        }
        int n = epoll_wait(ep, batch, 64, timeout);
        if (n < 0 && errno == EINTR) continue;
        check(n);
        for (int i = 0; i < n; ++i) {
            auto* c = static_cast<Client*>(batch[i].data.ptr);
            if (!c) {
                for (int j = 0; j < 64; ++j) {
                    int fd =
#ifdef MATCHED
                        mailbox ? receive_fd(listener) :
#endif
                        accept4(listener, nullptr, nullptr, SOCK_NONBLOCK | SOCK_CLOEXEC);
                    if (fd < 0 && (errno == EAGAIN || errno == EINTR)) break;
                    check(fd);
                    int one = 1;
                    check(setsockopt(fd, IPPROTO_TCP, TCP_NODELAY, &one, sizeof(one)));
                    auto client = std::make_unique<Client>(fd);
                    ev.data.ptr = client.get();
                    check(epoll_ctl(ep, EPOLL_CTL_ADD, fd, &ev));
                    live.emplace(fd, std::move(client));
                }
            } else if (!c->service(ep, timers)) {
                if (c->link.is_linked()) timers.remove(*c);
                live.erase(c->fd);
            }
        }
    }
    timers.clear();
    close(listener);
    close(ep);
}

int main(int argc, char** argv) {
    if (argc == 5 && argv[1] == "deadlines"sv) {
        measure(std::stoi(argv[2]), std::stoi(argv[3]), std::stoi(argv[4]));
        return 0;
    }
    if (argc != 5) return 2;
    work = argv[1] == "ws"sv ? WS : argv[1] == "redis"sv ? CACHE : HTTP;
    if (work != WS) {
        std::ifstream file(std::string(argv[3]) + "/" + argv[1] + ".bin", std::ios::binary);
        fixture.assign(std::istreambuf_iterator<char>(file), {});
        if (fixture.size() != (work == HTTP ? 1048660 : 71000)) return 3;
    }
    idle_ms = std::stoi(argv[4]);
    int workers = std::stoi(argv[2]);
    sockaddr_in addr{};
    addr.sin_family = AF_INET;
    addr.sin_addr.s_addr = htonl(INADDR_LOOPBACK);
    const char* cpus = nullptr;
#ifdef MATCHED
    cpus = std::getenv(work == WS ? "RILL_WS_WORKER_CPUS" : "RILL_NET_CPUS");
#endif
    std::vector<std::thread> loops;
    for (int i = 0; i < workers; ++i) {
        int fd = check(socket(AF_INET, SOCK_STREAM | SOCK_NONBLOCK | SOCK_CLOEXEC, 0));
        int one = 1;
        if (!cpus) check(setsockopt(fd, SOL_SOCKET, SO_REUSEPORT, &one, sizeof(one)));
        check(bind(fd, reinterpret_cast<sockaddr*>(&addr), sizeof(addr)));
        socklen_t len = sizeof(addr);
        check(getsockname(fd, reinterpret_cast<sockaddr*>(&addr), &len));
        check(listen(fd, 512));
#ifdef MATCHED
        if (cpus) {
            distribute(fd, ntohs(addr.sin_port), workers, cpus);
            return 0;
        }
#endif
        loops.emplace_back(loop, fd, false);
    }
    std::cout << ntohs(addr.sin_port) << std::endl;
    std::cin.get();
    stop = true;
    for (auto& t : loops) t.join();
}
