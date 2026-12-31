#ifdef _WIN32
#include "platform.h"

#include <cstdlib>
#include <cstring>
#include <map>
#include <mutex>

#define WIN32_LEAN_AND_MEAN
#ifndef NOMINMAX
#define NOMINMAX
#endif
#include <windows.h>
#include <share.h>

namespace race
{
namespace
{
std::string Utf8(const wchar_t* text)
{
    int size = WideCharToMultiByte(CP_UTF8, 0, text, -1, nullptr, 0, nullptr, nullptr);
    std::string to(size > 0 ? size : 1, 0);
    WideCharToMultiByte(CP_UTF8, 0, text, -1, to.data(), size, nullptr, nullptr);
    to.pop_back(); // the zero at the end
    return to;
}

std::wstring Wide(const std::string& text)
{
    int size = MultiByteToWideChar(CP_UTF8, 0, text.data(), static_cast<int>(text.size()), nullptr, 0);
    std::wstring to(size, 0);
    MultiByteToWideChar(CP_UTF8, 0, text.data(), static_cast<int>(text.size()), to.data(), size);
    return to;
}
}

void* Reserve(size_t bytes)
{
    void* p = VirtualAlloc(nullptr, bytes, MEM_RESERVE | MEM_COMMIT, PAGE_READWRITE);
    if (!p)
    {
        fprintf(stderr, "race: out of memory\n");
        abort();
    }
    return p;
}

void YieldThread() { SwitchToThread(); }

void SleepFor(uint32_t nanoseconds)
{
    // Sleep can't be shorter than the system's timer tick, which is up to
    // 15 ms, so short waits give up the processor until the time is over.
    if (nanoseconds >= 1000000)
    {
        Sleep(nanoseconds / 1000000);
        return;
    }
    LARGE_INTEGER frequency, now;
    QueryPerformanceFrequency(&frequency);
    QueryPerformanceCounter(&now);
    LONGLONG end = now.QuadPart + frequency.QuadPart * nanoseconds / 1000000000;
    while (now.QuadPart < end)
    {
        SwitchToThread();
        QueryPerformanceCounter(&now);
    }
}

int CurrentThreadId() { return static_cast<int>(GetCurrentThreadId()); }

int CurrentProcessId() { return static_cast<int>(GetCurrentProcessId()); }

void StackLimits(uintptr_t* low, uintptr_t* high)
{
    ULONG_PTR start = 0, end = 0;
    GetCurrentThreadStackLimits(&start, &end);
    *low = start;
    *high = end;
}

void NameOfThread(int id, char (&name)[16])
{
    // Not in every version that .NET supports, or in every import library.
    using Function = HRESULT(WINAPI*)(HANDLE, PWSTR*);
    static const auto get = reinterpret_cast<Function>(
        reinterpret_cast<void*>(GetProcAddress(GetModuleHandleW(L"kernelbase.dll"), "GetThreadDescription")));
    if (!get) return;
    HANDLE thread = OpenThread(THREAD_QUERY_LIMITED_INFORMATION, FALSE, id);
    if (!thread) return;
    PWSTR text = nullptr;
    if (SUCCEEDED(get(thread, &text)) && text)
    {
        std::string full = Utf8(text);
        if (!full.empty())
        {
            size_t size = full.size() < sizeof(name) - 1 ? full.size() : sizeof(name) - 1;
            // Not in the middle of a character.
            while (size > 0 && size < full.size() && (full[size] & 0xC0) == 0x80) size--;
            memcpy(name, full.data(), size);
            name[size] = 0;
        }
        LocalFree(text);
    }
    CloseHandle(thread);
}

FILE* CreateLog(const std::string& path) { return _wfsopen(Wide(path).c_str(), L"wb", _SH_DENYNO); }

const char* Setting(const char* name)
{
    static std::mutex lock;
    static std::map<std::string, std::string> values;
    std::lock_guard<std::mutex> hold(lock);
    auto found = values.find(name);
    if (found == values.end())
    {
        const wchar_t* value = _wgetenv(Wide(name).c_str());
        found = values.emplace(name, value ? Utf8(value) : "").first;
    }
    return found->second.empty() ? nullptr : found->second.c_str();
}

#ifdef RACE_UNWIND
Unwind FindUnwind(uintptr_t pc, uintptr_t stack, uintptr_t frame)
{
    // One real step, which Windows works out from the tables that every
    // method has, says how to take the same step the next time.
    Unwind to{pc, 8, 0, false};
    DWORD64 image = 0;
    // From the return address into the call, which may be the last instruction.
    PRUNTIME_FUNCTION function = RtlLookupFunctionEntry(pc - 1, &image, nullptr);
    if (!function) return to; // it has saved nothing

    for (PRUNTIME_FUNCTION f = function; f;)
    {
        auto* info = reinterpret_cast<const uint8_t*>(image + f->UnwindData);
        int pointer = info[3] & 15;
        if (pointer != 0 && pointer != 5) return {pc, 0, 0, false}; // native code that doesn't use rbp
        to.fromFrame |= pointer != 0;
        bool chained = (info[0] >> 3 & 4) != 0;
        f = chained ? reinterpret_cast<PRUNTIME_FUNCTION>(const_cast<uint8_t*>(info + 4 + 2 * ((info[2] + 1) & ~1))) : nullptr;
    }
    CONTEXT context{};
    KNONVOLATILE_CONTEXT_POINTERS saved{};
    context.ContextFlags = CONTEXT_CONTROL | CONTEXT_INTEGER;
    context.Rip = pc;
    context.Rsp = stack;
    context.Rbp = frame;
    void* handler = nullptr;
    DWORD64 establisher = 0;
    RtlVirtualUnwind(UNW_FLAG_NHANDLER, image, pc, function, &context, &handler, &establisher, &saved);
    to.caller = static_cast<uint32_t>(context.Rsp - (to.fromFrame ? frame : stack));
    // The integer registers come after 16 others. Not every SDK names them.
    if (PDWORD64 rbp = reinterpret_cast<PDWORD64*>(&saved)[16 + 5]) to.saved = static_cast<uint16_t>(context.Rsp - reinterpret_cast<uintptr_t>(rbp));
    return to;
}
#endif
}
#endif
