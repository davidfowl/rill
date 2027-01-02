// Writes the IL that calls the detector.
#pragma once
#include "il.h"
#include "metadata.h"

namespace race
{
inline void Emit(Bytes& to, uint16_t op) { AppendOp(to, op); }
inline void EmitToken(Bytes& to, uint16_t op, mdToken token) { AppendOp(to, op), Append<uint32_t>(to, token); }
inline void EmitVariable(Bytes& to, uint16_t op, int index) { AppendOp(to, op), Append(to, static_cast<uint16_t>(index)); }
inline void EmitConstant(Bytes& to, const void* value)
{
    AppendOp(to, CEE_LDC_I8), Append<uint64_t>(to, reinterpret_cast<uintptr_t>(value));
    AppendOp(to, CEE_CONV_I);
}

// What a hook gets from IL.
enum class Arg : uint8_t
{
    Object,
    Address, // as a byref, so that nothing it points to can move while the hook runs
    Int,
    Word, // as large as a pointer
};

// Calls hooks, each through a signature that has to fit its C++ declaration, or
// it doesn't compile: Call<Arg::Object, Arg::Int>(to, HookLockTryFor).
class HookCalls
{
    Metadata& metadata;
    std::unordered_map<const void*, mdSignature> signatures; // by the address of a Kinds

    template <Arg... A> static constexpr std::array<Arg, sizeof...(A)> Kinds{A...};
    template <class P> static constexpr bool Fits(Arg kind)
    {
        if (kind == Arg::Int) return std::is_integral_v<P> && sizeof(P) == 4;
        return std::is_pointer_v<P> || (kind == Arg::Word && std::is_integral_v<P> && sizeof(P) == sizeof(void*));
    }
    mdSignature Define(std::span<const Arg> kinds);

public:
    explicit HookCalls(Metadata& m) : metadata(m) {}

    template <Arg... A, class... P> void Call(Bytes& to, void (*hook)(P...))
    {
        static_assert(sizeof...(A) == sizeof...(P), "the hook has another number of arguments");
        static_assert((Fits<P>(A) && ...), "the hook has an argument of another kind");
        mdSignature& signature = signatures[&Kinds<A...>];
        if (!signature) signature = Define(Kinds<A...>);
        EmitConstant(to, reinterpret_cast<const void*>(hook));
        EmitToken(to, CEE_CALLI, signature);
    }
};
}
