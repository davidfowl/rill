// A few words for tests of the detector's C++, which run without .NET.
#pragma once
#include <cstdio>
#include <cstdlib>
#include <functional>
#include <map>
#include <string>
#include <thread>

using Tests = std::map<std::string, std::function<void()>>;

#define CHECK(...) \
    do \
    { \
        if (!(__VA_ARGS__)) \
        { \
            fprintf(stderr, "%s:%d: %s isn't true\n", __FILE__, __LINE__, #__VA_ARGS__); \
            exit(1); \
        } \
    } while (0)

// Each test needs a process of its own, since the detector can't start again.
inline int RunTest(const Tests& tests, int count, char** arguments)
{
    if (count < 2)
    {
        for (const auto& test : tests) puts(test.first.c_str());
        return 0;
    }
    tests.at(arguments[1])();
    return 0;
}

inline void OnThread(const std::function<void()>& work) { std::thread(work).join(); }
