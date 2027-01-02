// What the runtime loads: it rewrites modules as they arrive, tells the
// detector about GCs, and hands the races it finds to the reporter.
#include "callback_base.h"
#include "com.h"
#include "detector.h"
#include "instrument.h"
#include "locks.h"
#include "platform.h"
#include "reports.h"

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
std::string_view Text(const char* setting)
{
    const char* value = Setting(setting);
    return value ? value : "";
}

std::vector<std::string> List(std::string_view text)
{
    std::vector<std::string> to(1);
    for (char c : text)
        if (c == ',') to.emplace_back();
        else to.back() += c;
    return to;
}

// What makes no sense is as if it weren't there.
std::optional<uint32_t> Number(std::string_view text)
{
    uint32_t value = 0;
    auto [end, error] = std::from_chars(text.data(), text.data() + text.size(), value);
    return error == std::errc() && end == text.data() + text.size() && !text.empty() ? std::optional(value) : std::nullopt;
}

Reporter reporter; // of this process, which has one profiler

class Profiler : public CallbackBase
{
    ComPtr<ICorProfilerInfo10> profiler;
    ComPtr<ICorProfilerInfo13> handles; // null if deadlocks don't matter
    std::optional<Instrumenter> instrumenter;

    // From the start of a GC to its end, when no thread of the program runs.
    std::vector<uintptr_t> locks;
    std::vector<ObjectHandleID> lockHandles;

public:
    HRESULT STDMETHODCALLTYPE Initialize(IUnknown* unknown) override
    {
        if (FAILED(profiler.QueryFrom(unknown, IID_ICorProfilerInfo10))) return E_FAIL;
        Settings settings;
        settings.include = List(Text("RACE_INCLUDE"));
        settings.exclude = List(Text("RACE_EXCLUDE"));
        settings.sockets = !Setting("RACE_IGNORE_SOCKETS");
        settings.locks = !Setting("RACE_NO_DEADLOCKS");
        // Without these handles, which .NET 7 added, a GC would lose the locks.
        if (settings.locks && FAILED(handles.QueryFrom(unknown, IID_ICorProfilerInfo13))) return E_FAIL;

        // Every method is compiled from the IL we rewrite, never loaded as
        // machine code that was compiled ahead of time.
        DWORD events = COR_PRF_MONITOR_MODULE_LOADS | COR_PRF_DISABLE_ALL_NGEN_IMAGES;
        if (settings.locks) events |= COR_PRF_MONITOR_EXCEPTIONS;
        HRESULT hr = profiler->SetEventMask2(events, COR_PRF_HIGH_BASIC_GC);
        if (FAILED(hr)) return hr;

        Options options;
        if (auto megabytes = Number(Text("RACE_SHADOW_MB")))
            options.shadowEntries = std::bit_floor(std::clamp<size_t>(*megabytes, 1, 1 << 20) * ((size_t(1) << 20) / 64));
        options.delay = Number(Text("RACE_DELAY")).value_or(0);
        options.report = [](const Race& race) { reporter.Queue(race); };
        race::Initialize(options);
        if (settings.locks) InitializeLocks([](LockCycle&& cycle) { reporter.Queue(std::move(cycle)); });

        bool deadlocks = settings.locks;
        instrumenter.emplace(profiler.Get(), std::move(settings));
        ComPtr<ICorProfilerInfo10> forReports;
        if (FAILED(forReports.QueryFrom(unknown, IID_ICorProfilerInfo10))) return E_FAIL;
        reporter.Start(std::move(forReports), {.framework = Setting("RACE_FRAMEWORK") != nullptr, .verbose = Setting("RACE_VERBOSE") != nullptr,
                                               .deadlocks = deadlocks, .log = std::string(Text("RACE_LOG"))});
        return S_OK;
    }

    HRESULT STDMETHODCALLTYPE ModuleLoadFinished(ModuleID id, HRESULT status) override
    {
        if (FAILED(status)) return S_OK;
        Totals totals;
        if (auto module = instrumenter->Module(id, totals)) reporter.ModuleLoaded(std::move(module), totals);
        return S_OK;
    }

    // The code is still there until this returns.
    HRESULT STDMETHODCALLTYPE ModuleUnloadStarted(ModuleID id) override
    {
        reporter.ModuleUnloads(id);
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
        lockHandles.clear();
        return S_OK;
    }

    HRESULT STDMETHODCALLTYPE Shutdown() override
    {
        reporter.Stop();
        return S_OK;
    }
};

// A new object, which is gone if it isn't what the runtime asks for.
template <class T> HRESULT Create(REFIID riid, void** result)
{
    T* object = new T();
    object->AddRef();
    HRESULT hr = object->QueryInterface(riid, result);
    object->Release();
    return hr;
}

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
        return outer ? CLASS_E_NOAGGREGATION : Create<Profiler>(riid, result);
    }
    HRESULT STDMETHODCALLTYPE LockServer(BOOL) override { return S_OK; }
    virtual ~Factory() {}
};
}
}

RACE_EXPORT HRESULT STDMETHODCALLTYPE DllGetClassObject(REFCLSID classId, REFIID riid, LPVOID* result)
{
    if (!result || classId != kClassId) return E_FAIL;
    return race::Create<race::Factory>(riid, result);
}

RACE_EXPORT HRESULT STDMETHODCALLTYPE DllCanUnloadNow() { return S_FALSE; }
