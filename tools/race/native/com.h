// Owns a reference to one of the runtime's objects.
#pragma once
#include "standard.h"

#include "cor.h"
#include "corprof.h"

namespace race
{
template <class T> class ComPtr
{
    T* object = nullptr;

public:
    ComPtr() = default;
    ComPtr(ComPtr&& other) noexcept : object(std::exchange(other.object, nullptr)) {}
    ComPtr& operator=(ComPtr&& other) noexcept
    {
        std::swap(object, other.object);
        return *this;
    }
    ~ComPtr() { Reset(); }

    void Reset()
    {
        if (T* old = std::exchange(object, nullptr)) old->Release();
    }
    T* operator->() const { return object; }
    T* Get() const { return object; }
    explicit operator bool() const { return object; }

    // For a function that returns a new reference in its last argument.
    template <class U = void> U** Receive()
    {
        Reset();
        return reinterpret_cast<U**>(&object);
    }
    HRESULT QueryFrom(IUnknown* from, REFIID id) { return from->QueryInterface(id, Receive()); }
};
}
