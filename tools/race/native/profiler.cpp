// What the runtime loads: it rewrites modules as they arrive, tells the
// detector about GCs, and turns the races it finds into reports.
#include "callback_base.h"
#include "detector.h"
#include "instrument.h"
#include "locks.h"
#include "platform.h"

#ifdef _WIN32
#define RACE_EXPORT extern "C" // exported by librace.def
#else
#define RACE_EXPORT extern "C" __attribute__((visibility("default")))
#endif

// {6B1B3D6C-6B0F-4C39-9C8B-0C5B6D1C7A52}
static const GUID kClassId = {0x6B1B3D6C, 0x6B0F, 0x4C39, {0x9C, 0x8B, 0x0C, 0x5B, 0x6D, 0x1C, 0x7A, 0x52}};

namespace race
{
namespace
{
std::vector<std::string> List(const char* text)
{
    std::vector<std::string> to(1);
    for (; text && *text; text++)
        if (*text == ',') to.emplace_back();
        else to.back() += *text;
    return to;
}

std::string Quote(const std::string& s)
{
    std::string to = "\"";
    for (unsigned char c : s)
    {
        char escaped[8];
        if (c == '"' || c == '\\') { to += '\\'; to += c; }
        else if (c < 0x20) { snprintf(escaped, sizeof(escaped), "\\u%04x", c); to += escaped; }
        else to += c;
    }
    return to + "\"";
}

struct Frame
{
    ModuleInfo* module;
    uint32_t method, offset;
    std::string name;
};

class Profiler;
Profiler* instance;

class Profiler : public CallbackBase
{
    ICorProfilerInfo10* profiler = nullptr;
    Settings settings;
    Totals totals;
    bool verbose = false, internal = false;

    std::mutex modulesLock;
    std::unordered_map<ModuleID, ModuleInfo*> modules;

    std::mutex racesLock;
    std::condition_variable racesReady;
    std::vector<Race> races;
    std::vector<LockCycle> cycles;
    bool stopping = false;
    std::thread reporter;
    std::set<std::string> reported;
    FILE* log = nullptr;
    size_t hidden = 0;
    uint32_t limitsReported = 0;
    ICorProfilerInfo13* handles = nullptr;
    std::vector<uintptr_t> locks;
    std::vector<ObjectHandleID> lockHandles;

public:
    HRESULT STDMETHODCALLTYPE Initialize(IUnknown* unknown) override
    {
        if (FAILED(unknown->QueryInterface(IID_ICorProfilerInfo10, reinterpret_cast<void**>(&profiler)))) return E_FAIL;
        // Every method is compiled from the IL we rewrite, never loaded as
        // machine code that was compiled ahead of time.
        DWORD events = COR_PRF_MONITOR_MODULE_LOADS | COR_PRF_DISABLE_ALL_NGEN_IMAGES;
        if (!Setting("RACE_NO_DEADLOCKS")) events |= COR_PRF_MONITOR_EXCEPTIONS;
        HRESULT hr = profiler->SetEventMask2(events, COR_PRF_HIGH_BASIC_GC);
        if (FAILED(hr)) return hr;

        instance = this;
        settings.include = List(Setting("RACE_INCLUDE"));
        settings.exclude = List(Setting("RACE_EXCLUDE"));
        settings.sockets = !Setting("RACE_IGNORE_SOCKETS");
        settings.locks = !Setting("RACE_NO_DEADLOCKS");
        verbose = Setting("RACE_VERBOSE");
        internal = Setting("RACE_FRAMEWORK");
        Options options;
        if (const char* s = Setting("RACE_SHADOW_MB"))
            for (size_t want = atol(s) * (size_t(1) << 20) / 64, n = 1024; n <= want; n *= 2) options.shadowEntries = n;
        if (const char* s = Setting("RACE_DELAY")) options.delay = atol(s);
        options.report = [](const Race& race) { instance->Queue(race); };
        if (const char* path = Setting("RACE_LOG"))
        {
            // Child processes inherit the setting, so each has its own file.
            std::string file = std::string(path) + "." + std::to_string(CurrentProcessId());
            log = CreateLog(file);
        }
        if (!log) log = stderr;
        race::Initialize(options);
        if (!Setting("RACE_NO_DEADLOCKS"))
        {
            // Without these handles, which .NET 7 added, a GC would lose the locks.
            if (FAILED(unknown->QueryInterface(IID_ICorProfilerInfo13, reinterpret_cast<void**>(&handles)))) return E_FAIL;
            InitializeLocks([](LockCycle&& cycle) { instance->Queue(std::move(cycle)); });
        }
        reporter = std::thread([this] { ReportRaces(); });
        return S_OK;
    }

    HRESULT STDMETHODCALLTYPE ModuleLoadFinished(ModuleID id, HRESULT status) override
    {
        if (FAILED(status)) return S_OK;
        Totals added;
        ModuleInfo* module = InstrumentModule(profiler, id, settings, added);
        std::lock_guard<std::mutex> hold(modulesLock);
        if (module) modules[id] = module;
        totals.modules += added.modules, totals.methods += added.methods, totals.sites += added.sites;
        totals.atomics += added.atomics, totals.skipped += added.skipped, totals.failed += added.failed;
        if (!added.unknown.empty())
        {
            std::string names;
            for (const std::string& n : added.unknown) names += (names.empty() ? "" : ", ") + n;
            Missed("this version of .NET isn't known, and reports may be wrong. It has no " + names);
        }
        if (added.untested) Missed(".NET " + std::to_string(added.untested) + " isn't tested, and reports may be wrong");
        if (module && !module->framework && added.failed) Missed(std::to_string(added.failed) + " methods of " + module->name + " couldn't be read, and aren't checked");
        if (verbose && module)
            fprintf(log, "#%s%s: %zu methods, %zu accesses, %zu atomics, %zu skipped, %zu failed\n", module->name.c_str(),
                    module->framework ? " (framework)" : "", added.methods, added.sites, added.atomics, added.skipped, added.failed);
        return S_OK;
    }

    // Control is about to pass to a catch block.
    HRESULT STDMETHODCALLTYPE ExceptionCatcherEnter(FunctionID, ObjectID) override
    {
        LockCallFailed();
        return S_OK;
    }

    HRESULT STDMETHODCALLTYPE GarbageCollectionStarted(int, BOOL[], COR_PRF_GC_REASON) override
    {
        Barrier();
        if (!handles) return S_OK;
        locks = LockAddresses();
        lockHandles.assign(locks.size(), nullptr);
        for (size_t i = 0; i < locks.size(); i++) handles->CreateHandle(locks[i], COR_PRF_HANDLE_TYPE_WEAK, &lockHandles[i]);
        return S_OK;
    }

    HRESULT STDMETHODCALLTYPE GarbageCollectionFinished() override
    {
        if (!handles) return S_OK;
        std::vector<uintptr_t> now(locks.size());
        for (size_t i = 0; i < locks.size(); i++)
        {
            if (!lockHandles[i]) continue;
            ObjectID object = 0;
            if (SUCCEEDED(handles->GetObjectIDFromHandle(lockHandles[i], &object))) now[i] = object;
            handles->DestroyHandle(lockHandles[i]);
        }
        MoveLocks(locks, now);
        locks.clear();
        return S_OK;
    }

    HRESULT STDMETHODCALLTYPE Shutdown() override
    {
        {
            std::lock_guard<std::mutex> hold(racesLock);
            stopping = true;
        }
        racesReady.notify_one();
        if (reporter.joinable()) reporter.join();
        if (verbose)
        {
            for (uint32_t stack : StillHeld())
            {
                uintptr_t frames[kMaxFrames];
                int count = StackFrames(stack, frames);
                std::string where;
                for (int i = 0; i < count; i++)
                {
                    Frame f;
                    if (Resolve(frames[i], f)) where += (where.empty() ? "" : " < ") + f.name;
                }
                fprintf(log, "#still held: %s\n", where.c_str());
            }
            Counters c = GetCounters();
            fprintf(log, "#%zu races, %zu hidden in the framework, %llu GCs, %llu words evicted, %llu stacks (%llu lost)\n",
                    reported.size(), hidden, (unsigned long long)c.barriers, (unsigned long long)c.evictions,
                    (unsigned long long)c.stacks, (unsigned long long)c.stacksLost);
        }
        fflush(log);
        return S_OK;
    }

private:
    // Runs inside a hook, so only hands the race over.
    void Queue(const Race& race)
    {
        static std::atomic<uint64_t> seen[4096];
        uint64_t a = reinterpret_cast<uintptr_t>(race.current.site) ^ race.current.frames[1] * 31;
        uint64_t b = reinterpret_cast<uintptr_t>(race.previous.site) ^ race.previous.frames[1] * 31;
        uint64_t key = (a + b) * 0x9E3779B97F4A7C15ull ^ (a ^ b);
        if (seen[key >> 52].exchange(key) == key) return;
        std::lock_guard<std::mutex> hold(racesLock);
        if (stopping) return;
        if (races.size() > 10000) return Hit(kReportsWaiting);
        races.push_back(race);
        for (Access* access : {&races.back().current, &races.back().previous}) NameOfThread(access->thread, access->threadName);
        racesReady.notify_one();
    }

    void Queue(LockCycle&& cycle)
    {
        for (LockStep& step : cycle.steps) NameOfThread(step.thread, step.threadName);
        std::lock_guard<std::mutex> hold(racesLock);
        if (stopping) return;
        if (cycles.size() > 1000) return Hit(kReportsWaiting);
        cycles.push_back(std::move(cycle));
        racesReady.notify_one();
    }

    // On a thread of its own, since the runtime only answers these questions
    // to threads that aren't running managed code.
    void ReportRaces()
    {
        auto looked = std::chrono::steady_clock::now();
        for (;;)
        {
            std::vector<Race> batch;
            std::vector<LockCycle> locked;
            bool last;
            {
                std::unique_lock<std::mutex> hold(racesLock);
                racesReady.wait_for(hold, std::chrono::milliseconds(500), [&] { return stopping || !races.empty() || !cycles.empty(); });
                batch.swap(races);
                locked.swap(cycles);
                last = stopping;
            }
            for (const Race& race : batch) Report(race);
            for (const LockCycle& cycle : locked) Report(cycle);
            ReportLimits();
            fflush(log);
            if (last) return;
            auto time = std::chrono::steady_clock::now();
            if (handles && time - looked > std::chrono::milliseconds(400)) looked = time, FindStuckThreads();
        }
    }

    ModuleInfo* Find(ModuleID id)
    {
        std::lock_guard<std::mutex> hold(modulesLock);
        auto found = modules.find(id);
        return found == modules.end() ? nullptr : found->second;
    }

    static uint32_t OriginalOffset(ModuleInfo* module, uint32_t method, uint32_t offset)
    {
        auto map = module->offsets.find(method);
        if (map == module->offsets.end()) return offset;
        uint32_t found = 0;
        for (auto& [now, was] : map->second)
            if (now <= offset) found = was;
        return found;
    }

    bool Resolve(uintptr_t pc, Frame& frame)
    {
        FunctionID function;
        ReJITID rejit;
        pc--; // from the return address into the call
        if (FAILED(profiler->GetFunctionFromIP3(reinterpret_cast<LPCBYTE>(pc), &function, &rejit)) || !function) return false;
        ModuleID module;
        mdToken token;
        if (FAILED(profiler->GetFunctionInfo(function, nullptr, &module, &token))) return false;
        frame.module = Find(module);
        if (!frame.module) return false;
        frame.method = token;
        frame.offset = 0;
        frame.name = MethodName(frame.module->import, token);

        UINT_PTR starts[16];
        ULONG32 count = 0;
        if (FAILED(profiler->GetNativeCodeStartAddresses(function, rejit, 16, &count, starts))) return true;
        for (ULONG32 i = 0; i < std::min<ULONG32>(count, 16); i++)
        {
            COR_PRF_CODE_INFO code[4];
            ULONG32 parts = 0;
            if (FAILED(profiler->GetCodeInfo4(starts[i], 4, &parts, code))) continue;
            uint32_t native = 0;
            bool inside = false;
            for (ULONG32 p = 0; p < std::min<ULONG32>(parts, 4) && !inside; p++)
            {
                inside = pc >= code[p].startAddress && pc < code[p].startAddress + code[p].size;
                native += inside ? pc - code[p].startAddress : code[p].size;
            }
            if (!inside) continue;
            std::vector<COR_DEBUG_IL_TO_NATIVE_MAP> map(4096);
            ULONG32 entries = 0;
            if (FAILED(profiler->GetILToNativeMapping3(starts[i], map.size(), &entries, map.data()))) return true;
            uint32_t best = 0;
            int32_t il = -1;
            for (ULONG32 e = 0; e < std::min<ULONG32>(entries, map.size()); e++)
                if (static_cast<int32_t>(map[e].ilOffset) >= 0 && map[e].nativeStartOffset <= native && map[e].nativeStartOffset >= best)
                {
                    best = map[e].nativeStartOffset;
                    il = map[e].ilOffset;
                }
            if (il >= 0) frame.offset = OriginalOffset(frame.module, token, il);
            return true;
        }
        return true;
    }

    std::vector<Frame> Frames(const Access& access)
    {
        std::vector<Frame> frames;
        Frame top;
        top.module = Find(access.site->module);
        if (!top.module) return frames;
        top.method = access.site->method;
        top.offset = access.site->offset;
        top.name = MethodName(top.module->import, top.method);
        frames.push_back(top);
        for (int i = 0; i < access.frameCount; i++)
        {
            Frame f;
            if (!Resolve(access.frames[i], f)) continue;
            // The first is the method with the access, or one it's inlined in.
            if (i == 0 && f.module == top.module && f.method == top.method) continue;
            frames.push_back(f);
        }
        return frames;
    }

    // Memory that the framework reads and writes on behalf of its caller.
    static bool ForCaller(const Frame& f)
    {
        if (!f.module->framework) return false;
        for (const char* t : {"System.Buffer.", "System.SpanHelpers.", "System.Span`1.", "System.ReadOnlySpan`1.", "System.Memory`1.",
                              "System.ReadOnlyMemory`1.", "System.MemoryExtensions.", "System.Array.", "System.Collections.",
                              "System.Text.StringBuilder", "System.Runtime.InteropServices.Marshal.", "System.Linq.", "System.Runtime.CompilerServices.Unsafe."})
            if (f.name.rfind(t, 0) == 0) return true;
        return false;
    }

    static size_t FirstOfUser(const std::vector<Frame>& frames)
    {
        size_t i = 0;
        while (i < frames.size() && ForCaller(frames[i])) i++;
        return i < frames.size() && !frames[i].module->framework ? i : frames.size();
    }

    void Report(const Race& race)
    {
        std::vector<Frame> now = Frames(race.current), before = Frames(race.previous);
        size_t a = FirstOfUser(now), b = FirstOfUser(before);
        if (a == now.size() || b == before.size())
        {
            hidden++;
            if (!internal || now.empty() || before.empty()) return;
            a = b = 0;
        }
        auto key = [](const Frame& f) { return std::to_string(f.module->id) + ":" + std::to_string(f.method) + ":" + std::to_string(f.offset); };
        std::string first = key(now[a]), second = key(before[b]);
        if (!reported.insert(std::min(first, second) + "/" + std::max(first, second)).second) return;

        std::string line = "{\"address\":\"0x";
        char address[32];
        snprintf(address, sizeof(address), "%llx", (unsigned long long)race.address);
        line += address;
        line += "\",\"pid\":" + std::to_string(CurrentProcessId());
        line += ",\"current\":" + Describe(race.current, now) + ",\"previous\":" + Describe(race.previous, before) + "}\n";
        fwrite(line.data(), 1, line.size(), log);
    }

    // Silence after one of these doesn't mean that all is well.
    void ReportLimits()
    {
        uint32_t now = LimitsHit(), added = now & ~limitsReported;
        limitsReported = now;
        if (added & kStacksFull) Missed("there were too many different stacks to keep, so some accesses aren't checked");
        if (added & kLocksHeld) Missed("a thread held more than 32 locks, and deadlocks with the rest aren't seen");
        if (added & kLockOrders) Missed("there were more than 262,144 orders of locks, and later ones aren't checked for deadlocks");
        if (added & kReportsWaiting) Missed("there were too many reports at once");
    }

    void Missed(const std::string& what) { fprintf(log, "{\"missed\":%s}\n", Quote(what).c_str()); }

    std::string TypeOf(uintptr_t id)
    {
        CorElementType element;
        ClassID of;
        ULONG rank;
        if (!id) return "";
        if (profiler->IsArrayClass(id, &element, &of, &rank) == S_OK) return "array";
        ModuleID module;
        mdTypeDef type;
        ULONG32 arguments;
        if (FAILED(profiler->GetClassIDInfo2(id, &module, &type, nullptr, 0, &arguments, nullptr))) return "";
        ModuleInfo* info = Find(module);
        return info ? TypeName(info->import, type) : "";
    }

    std::string Describe(const LockSite* site)
    {
        ModuleInfo* module = site ? Find(site->module) : nullptr;
        if (!module) return "null";
        static const char* const kinds[] = {"", "this", "parameter", "local", "field", "type", "method"};
        std::string name;
        if (site->kind == LockSite::Parameter) name = ParameterName(module->import, site->method, site->token);
        if (site->kind == LockSite::Field || site->kind == LockSite::Result)
            name = TypeFromToken(site->token) == mdtMethodDef ? MethodName(module->import, site->token) : MemberName(module->import, site->token);
        if (site->kind == LockSite::Type) name = TypeName(module->import, site->token);
        return std::string("{\"kind\":\"") + kinds[site->kind] + "\",\"name\":" + Quote(name) + ",\"element\":" + (site->element ? "true" : "false") +
               ",\"module\":" + Quote(module->path) + ",\"method\":" + std::to_string(site->method) + ",\"offset\":" + std::to_string(site->offset) +
               ",\"local\":" + std::to_string(site->kind == LockSite::Local ? static_cast<int>(site->token) : -1) + "}";
    }

    static const char* KindOf(LockStep::Kind kind) { return kind == LockStep::Lock ? "\"\"" : kind == LockStep::Task ? "\"task\"" : "\"thread\""; }

    // A lock that the framework takes for itself isn't the program's business,
    // unless one of its own is in the same cycle.
    void Report(const LockCycle& cycle)
    {
        std::string line = std::string("{\"stuck\":") + (cycle.stuck ? "true" : "false") + ",\"pid\":" + std::to_string(CurrentProcessId()) + ",\"steps\":[";
        bool users = false;
        for (size_t i = 0; i < cycle.steps.size(); i++)
        {
            const LockStep& step = cycle.steps[i];
            line += std::string(i ? "," : "") + "{\"thread\":" + std::to_string(step.thread) + ",\"threadName\":" + Quote(step.threadName);
            static const char* const names[] = {",\"holds\":", ",\"asks\":", ",\"wanted\":"};
            for (int which = 0; which < 3; which++)
            {
                bool holds = which == 0;
                const LockStack& stack = holds ? step.holds : which == 1 ? step.asks : step.wanted;
                std::vector<Frame> frames;
                for (int f = 0; f < stack.count; f++)
                {
                    Frame frame;
                    if (!Resolve(stack.frames[f], frame)) continue;
                    // The methods of the lock itself say nothing.
                    if (frames.empty() && (frame.name.rfind("System.Threading.Monitor.", 0) == 0 || frame.name.rfind("System.Threading.Lock", 0) == 0 ||
                                           frame.name.rfind("System.Threading.ReaderWriterLockSlim.", 0) == 0 || frame.name.rfind("System.Threading.Semaphore", 0) == 0 ||
                                           frame.name.rfind("System.Threading.WaitHandle.", 0) == 0)) continue;
                    if (frames.empty() && !holds && step.asksKind != LockStep::Lock &&
                        (frame.name.rfind("System.Threading.Tasks.Task", 0) == 0 || frame.name.rfind("System.Threading.Thread.", 0) == 0 ||
                         frame.name.rfind("System.Runtime.CompilerServices.", 0) == 0)) continue;
                    frames.push_back(frame);
                }
                users |= !frames.empty() && !frames[0].module->framework;
                line += names[which] + Describe(frames);
            }
            line += std::string(",\"back\":") + (step.back ? "true" : "false") + ",\"type\":" + Quote(TypeOf(step.type)) +
                    ",\"runs\":" + KindOf(step.holdsKind) + ",\"awaits\":" + KindOf(step.asksKind) + ",\"indirect\":" + (step.indirect ? "true" : "false") +
                    ",\"semaphore\":" + (step.semaphore ? "true" : "false") + ",\"holdsLock\":" + Describe(step.holdsSite) + ",\"asksLock\":" + Describe(step.asksSite) + ",\"wantedLock\":" + Describe(step.wantedSite) + "}";
        }
        line += "]}\n";
        if (!users && !internal) hidden++;
        else fwrite(line.data(), 1, line.size(), log);
    }

    static std::string Describe(const Access& access, const std::vector<Frame>& frames)
    {
        std::string member;
        if (access.site->member) member = MemberName(frames[0].module->import, access.site->member);
        std::string to = "{\"write\":";
        to += access.write ? "true" : "false";
        if (access.site->atomic) to += ",\"atomic\":true";
        to += ",\"thread\":" + std::to_string(access.thread) + ",\"threadName\":" + Quote(access.threadName) + ",\"member\":" + Quote(member) + ",\"frames\":";
        return to + Describe(frames) + "}";
    }

    static std::string Describe(const std::vector<Frame>& frames)
    {
        std::string to = "[";
        for (size_t i = 0; i < frames.size(); i++)
        {
            const Frame& f = frames[i];
            to += std::string(i ? "," : "") + "{\"module\":" + Quote(f.module->path) + ",\"token\":" + std::to_string(f.method) +
                  ",\"offset\":" + std::to_string(f.offset) + ",\"name\":" + Quote(f.name) + ",\"framework\":" + (f.module->framework ? "true" : "false") + "}";
        }
        return to + "]";
    }
};

class Factory : public IClassFactory
{
    std::atomic<int> refs{0};

public:
    HRESULT STDMETHODCALLTYPE QueryInterface(REFIID riid, void** result) override
    {
        if (riid != IID_IUnknown && riid != IID_IClassFactory)
        {
            *result = nullptr;
            return E_NOINTERFACE;
        }
        *result = this;
        AddRef();
        return S_OK;
    }
    ULONG STDMETHODCALLTYPE AddRef() override { return ++refs; }
    ULONG STDMETHODCALLTYPE Release() override
    {
        int n = --refs;
        if (n == 0) delete this;
        return n;
    }
    HRESULT STDMETHODCALLTYPE CreateInstance(IUnknown* outer, REFIID riid, void** result) override
    {
        return outer ? CLASS_E_NOAGGREGATION : (new Profiler())->QueryInterface(riid, result);
    }
    HRESULT STDMETHODCALLTYPE LockServer(BOOL) override { return S_OK; }
    virtual ~Factory() {}
};
}
}

RACE_EXPORT HRESULT STDMETHODCALLTYPE DllGetClassObject(REFCLSID classId, REFIID riid, LPVOID* result)
{
    if (!result || classId != kClassId) return E_FAIL;
    return (new race::Factory())->QueryInterface(riid, result);
}

RACE_EXPORT HRESULT STDMETHODCALLTYPE DllCanUnloadNow() { return S_FALSE; }
