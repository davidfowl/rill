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

void NameOfThread(int id, std::array<char, 16>& name)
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
            size_t size = full.size() < name.size() - 1 ? full.size() : name.size() - 1;
            // Not in the middle of a character.
            while (size > 0 && size < full.size() && (full[size] & 0xC0) == 0x80) size--;
            memcpy(name.data(), full.data(), size);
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
Unwind FindUnwind(uintptr_t pc)
{
    // Every method has a table that says how its start changed the stack
    // pointer and where it saved registers. RtlVirtualUnwind could undo that,
    // but it reads the stack without checks, and a return address isn't always
    // one: .NET replaces some for a while to stop a thread.
    const Unwind end{pc, 0, 0, false};
    DWORD64 image = 0;
    // From the return address into the call, which may be the last instruction.
    PRUNTIME_FUNCTION function = RtlLookupFunctionEntry(pc - 1, &image, nullptr);
    if (!function) return {pc, 8, Unwind::kUnchanged, false}; // it has saved nothing

    bool fromFrame = false;
    int64_t base = 0, at = 0, rbp = INT64_MAX; // from the stack pointer, or the frame pointer
    for (PRUNTIME_FUNCTION f = function; f;)
    {
        auto* info = reinterpret_cast<const uint8_t*>(image + f->UnwindData);
        auto* codes = reinterpret_cast<const uint16_t*>(info + 4);
        int version = info[0] & 7, count = info[2], pointer = info[3] & 15;
        if (version != 1 && version != 2) return end;
        if (pointer != 0 && pointer != 5) return end; // native code that doesn't use rbp
        if (f == function && pc - image - f->BeginAddress < info[1]) return end; // not done with its start
        if (pointer) base = -16 * (info[3] >> 4);
        for (int i = 0; i < count;)
        {
            int operation = codes[i] >> 8 & 15, more = codes[i] >> 12;
            auto large = [&] { return codes[i + 1] | static_cast<int64_t>(codes[i + 2]) << 16; };
            switch (operation)
            {
            case 0: // a register is pushed
                if (more == 5) rbp = at;
                at += 8;
                i += 1;
                break;
            case 1: // much space is taken
                at += more ? large() : codes[i + 1] * 8;
                i += more ? 3 : 2;
                break;
            case 2: // a little space is taken
                at += more * 8 + 8;
                i += 1;
                break;
            case 3: // the frame pointer is set
                fromFrame = true;
                at = base;
                i += 1;
                break;
            case 4: // a register is stored
                if (more == 5) rbp = base + codes[i + 1] * 8;
                i += 2;
                break;
            case 5: // and further away
                if (more == 5) rbp = base + large();
                i += 3;
                break;
            case 6: // about the end of the method
            case 8: // a vector register is stored
                i += 2;
                break;
            case 9: // and further away
                i += 3;
                break;
            default:
                // 10 is where Windows interrupted a thread, such as when it used a
                // null reference. What is above it isn't a call. The rest is unknown.
                return end;
            }
        }
        bool chained = (info[0] >> 3 & 4) != 0;
        f = chained ? reinterpret_cast<PRUNTIME_FUNCTION>(const_cast<uint8_t*>(info + 4 + 2 * ((count + 1) & ~1))) : nullptr;
    }
    int64_t caller = at + 8; // over the return address
    if (caller != static_cast<int32_t>(caller)) return end;
    return {pc, static_cast<int32_t>(caller), rbp == INT64_MAX ? Unwind::kUnchanged : static_cast<int32_t>(caller - rbp), fromFrame};
}
#endif
}
#endif
