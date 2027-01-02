#include "lock_state.h"

#include <algorithm>

namespace race
{
namespace
{
constexpr size_t kMaxEdges = 1 << 18;
constexpr size_t kMaxCycle = 5; // threads
constexpr int kMaxSteps = 20000; // to look for one circle, while other threads may wait

template <class Node> uint64_t HashOf(const Node* from, const Node* to, uint64_t serial, const std::vector<Node*>& locks)
{
    uint64_t h = Mix(Mix(Mix(4, AddressOf(from)), AddressOf(to)), serial);
    for (const Node* n : locks) h = Mix(h, AddressOf(n));
    return h;
}
}

LockOrder::Node* LockOrder::NodeOf(uintptr_t lock, uintptr_t type)
{
    std::unique_ptr<Node>& node = nodes[lock];
    if (!node) node = std::make_unique<Node>(Node{lock, type, ++last, 0, {}, {}});
    return node.get();
}

// Makes room in the line for an edge, as Pearce and Kelly do: only what is between
// the two and has to do with them changes places. False if it closes a circle.
bool LockOrder::PutInLine(Node* from, Node* to)
{
    if (from->place < to->place) return true;
    if (from == to) return false;
    if (to->out.empty()) return to->place = ++last, true;
    if (from->in.empty()) return from->place = --first, true;

    std::vector<Node*> after{to}, before{from};
    to->seen = ++searches;
    for (size_t i = 0; i < after.size(); i++)
        for (const Edge& e : after[i]->out)
        {
            if (e.closes || e.to->seen == searches || e.to->place > from->place) continue;
            if (e.to == from) return false;
            e.to->seen = searches;
            after.push_back(e.to);
        }
    from->seen = ++searches;
    for (size_t i = 0; i < before.size(); i++)
        for (Node* n : before[i]->in)
            if (n->seen != searches && n->place > to->place) n->seen = searches, before.push_back(n);

    std::vector<int64_t> places;
    for (auto* some : {&before, &after})
    {
        std::ranges::sort(*some, {}, &Node::place);
        for (const Node* n : *some) places.push_back(n->place);
    }
    std::ranges::sort(places);
    size_t next = 0;
    for (auto* some : {&before, &after})
        for (Node* n : *some) n->place = places[next++];
    return true;
}

// Looks for a way from the last edge's lock to `end`, where the first one starts.
// It is a possible deadlock only if every step is by a different thread, and no
// lock is held at two of the steps: that one would keep the threads apart.
bool LockOrder::FindWay(Path& path, const Node* end, int& steps)
{
    for (const Edge& e : path.back()->to->out)
    {
        if (--steps < 0) return false;
        bool fits = std::ranges::all_of(path, [&](const Edge* p)
            { return p->serial != e.serial && std::ranges::find_first_of(p->locks, e.locks) == p->locks.end(); });
        if (!fits) continue;
        path.push_back(&e);
        if (e.to == end || (path.size() < kMaxCycle && FindWay(path, end, steps))) return true;
        path.pop_back();
    }
    return false;
}

// For an order of locks that only could go wrong, the semaphores in it have to
// be known to work as locks.
bool LockOrder::AllLocks(const Path& path)
{
    for (const Edge* e : path)
    {
        const Semaphore* s = semaphores.Find(e->to->lock);
        if (s && !s->mutex && (s->shared || !s->returned)) return false;
    }
    return true;
}

void LockOrder::Report(const Node* from, const Edge& edge)
{
    if (!closing) return;
    Path path{&edge};
    int steps = kMaxSteps;
    bool found = FindWay(path, from, steps);
    if (steps < 0) Hit(kLockCycles);
    if (!found || !AllLocks(path)) return;
    uint64_t key = 0;
    for (const Edge* e : path) key += Mix(Mix(1, e->holds), e->asks);
    if (!reported.insert(key).second) return;
    LockCycle cycle;
    const Node* holding = path.back()->to;
    for (const Edge* e : path)
    {
        LockStep step;
        step.thread = e->thread;
        step.holds = e->holds, step.holdsSite = e->holdsSite;
        step.asks = e->asks, step.asksSite = e->asksSite;
        step.type = holding->type;
        step.back = e->back;
        step.semaphore = semaphores.CountsOnly(holding->lock);
        cycle.steps.push_back(step);
        holding = e->to;
    }
    reportCycle(std::move(cycle));
}

void LockOrder::Remember(const LockThread& t, uintptr_t lock, uint32_t stack)
{
    if (edges >= kMaxEdges) return Hit(kLockOrders);
    std::vector<Node*> locks;
    std::vector<const Held*> held;
    for (int i = 0; i < t.count; i++)
        if (const Held& h = t.held[i]; !h.away) held.push_back(&h), locks.push_back(NodeOf(h.lock, h.type));
    Node* to = NodeOf(lock, LoadWord(lock));
    for (size_t i = 0; i < held.size(); i++)
    {
        Node* from = locks[i];
        if (from == to) continue; // a semaphore that this thread already has
        if (!known.insert(HashOf(from, to, t.serial, locks)).second) continue;
        bool closes = !PutInLine(from, to);
        from->out.push_back({to, t.serial, t.id, held[i]->stack, stack, held[i]->site, t.pendingSite, t.IsAway(lock), closes, locks});
        edges++;
        if (closes) closing++;
        else to->in.push_back(from);
        Report(from, from->out.back());
    }
}

void LockOrder::Confirm(uintptr_t semaphore)
{
    auto node = nodes.find(semaphore);
    if (node == nodes.end()) return;
    for (const Edge& e : node->second->out) Report(node->second.get(), e);
}

void LockOrder::AddAddresses(Addresses& to)
{
    for (auto& [lock, node] : nodes) to.insert(lock);
}

void LockOrder::Move(const Moves& now)
{
    std::unordered_map<uintptr_t, std::unique_ptr<Node>> kept;
    std::vector<std::unique_ptr<Node>> dead;
    for (auto& [lock, node] : nodes)
    {
        node->lock = now(lock);
        node->in.clear();
        if (node->lock) kept[node->lock] = std::move(node);
        else dead.push_back(std::move(node));
    }
    nodes.swap(kept);
    known.clear();
    edges = closing = 0;
    auto isDead = [](const Node* n) { return !n->lock; };
    for (auto& [lock, node] : nodes)
    {
        if (!dead.empty()) std::erase_if(node->out, [&](const Edge& e) { return isDead(e.to); });
        for (Edge& e : node->out)
        {
            if (!dead.empty()) std::erase_if(e.locks, isDead);
            known.insert(HashOf(node.get(), e.to, e.serial, e.locks));
            if (e.closes) closing++;
            else e.to->in.push_back(node.get());
        }
        edges += node->out.size();
    }
}
}
