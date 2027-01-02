// Adds calls to the detector to one method.
#pragma once
#include "emit.h"
#include "evaluation.h"
#include "instrument.h"

namespace race
{
// What the methods of a module share.
struct ModuleContext
{
    ICorProfilerInfo10* profiler;
    ModuleInfo& module;
    const Settings& settings;
    const Runtime& runtime;
    Totals& totals;
    Members members{module.metadata, runtime};
    HookCalls hooks{module.metadata};
};

// Which of the things a method does are followed.
struct Aspects
{
    bool memory = false, statics = false, atomics = false;
    const Edge* edge = nullptr;
    bool synchronized = false; // and only the runtime knows
    bool completion = false;   // has fields that IsCompletion is about
    bool suspends = false;     // without a call that we could see
    bool initializer = false;  // a static constructor
};

class Rewriter
{
public:
    // The body is the method's own, and is only used by these two.
    Rewriter(ModuleContext& context, mdMethodDef method, const MethodInfo& info, const MethodSig& sig, Method& body, const Aspects& aspects);
    // Nothing if there is nothing to add.
    std::optional<Bytes> Run();

private:
    ModuleInfo& module;
    const Settings& settings;
    Totals& totals;
    Members& members;
    HookCalls& hooks;
    const mdMethodDef method;
    const MethodInfo& info;
    const MethodSig& sig;
    Method& body;
    const Aspects follow;
    Evaluation values;
    const int firstAdded; // the number of the first local that we add
    std::vector<Sig> added;
    std::vector<bool> inUse; // by the code for one instruction
    bool changed = false;

    // ---- rewriter.cpp
    template <Arg... A, class F> void Call(Bytes& to, F* hook)
    {
        hooks.Call<A...>(to, hook);
        changed = true;
    }
    int NewLocal(const Sig& type);
    int Temporary(const Sig& type); // a local for this instruction only
    Instruction& Start(size_t i);   // code goes ahead of an instruction's prefixes
    Bytes& Ahead(size_t i) { return Start(i).before; }
    bool HasPrefix(size_t i, uint16_t prefix) const;
    bool IsVolatile(size_t i) const { return follow.atomics && HasPrefix(i, CEE_VOLATILE); }
    const Site* NewSite(uint32_t offset, mdToken member = 0, int size = 0, bool write = false, bool atomic = false, bool reference = false);
    void NoTailCalls();
    std::optional<Bytes> Write();

    void Visit(size_t i);
    const Sig* TypeOnTop() const { return values.Below(0) ? &values.Below(0)->type : nullptr; }
    Sig TypeOfValue(mdToken token) const;
    // Calls a memory hook for the address on the stack, which it consumes.
    void Access(Bytes& to, size_t i, const Sig& type, mdToken token, mdToken member, bool write);
    void AcquireAfter(size_t i, bool reference); // the same, after the instruction
    void ReleaseBefore(Bytes& to);
    bool IsIgnored(const Field& f) const;
    bool IsCompletion(const Field& f) const;
    void LoadField(size_t i, mdToken token);
    void StoreField(size_t i, mdToken token);
    void LoadStatic(size_t i, mdToken token);
    void StoreStatic(size_t i, mdToken token);
    void Load(size_t i, const Sig& type, mdToken token = 0);
    void Store(size_t i, const Sig& onStack, const Sig& type, mdToken token = 0);
    void ElementAddress(Bytes& to, const Sig& type, mdToken token);
    void LoadElement(size_t i, const Sig& type, mdToken token = 0);
    void StoreElement(size_t i, const Sig& onStack, const Sig& type, mdToken token = 0);
    void CopyObject(size_t i, mdToken token);
    void Block(size_t i, bool copy);

    void VisitCall(size_t i, mdToken token);
    void SystemCall(size_t i, int io);
    void NameLock(size_t i, const Callee& c);

    // ---- edge_code.cpp
    void AddEdge(const Edge& edge);
    void AroundCall(size_t i, const Callee& c); // of a method that has no code to put the edge in
    void Synchronized();
    // `locals` has the arguments, if this is around a call.
    void EdgeCode(Bytes& to, std::string_view what, const MethodSig& of, const std::vector<int>* locals = nullptr);
    void Succeeded(Bytes& to);
};
}
