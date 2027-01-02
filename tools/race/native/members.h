// Looks up what the IL of a module refers to: fields, methods and types.
#pragma once
#include "edges.h"
#include "metadata.h"

namespace race
{
struct Field
{
    Sig type; // empty if it can't be told
    std::string name;
    bool readonly = false, threadStatic = false;
};

enum class Atomic { No, Load, Store, Exchange };

struct Callee
{
    bool known = false; // that is, sig
    MethodSig sig;
    mdToken owner = 0;
    Atomic atomic = Atomic::No;
    int io = 0;              // see SystemCallDoes
    bool locks = false;      // takes the lock that is its first argument
    bool async = false;      // gets a semaphore that way
    bool suspends = false;   // the async method that calls it
    bool typeObject = false; // Type.GetTypeFromHandle
    const Edge* edge = nullptr; // has no code to change, so its callers are changed
};

class Members
{
    Metadata& metadata;
    const Runtime& runtime;
    std::unordered_map<uint32_t, Field> fields;
    std::unordered_map<uint32_t, Callee> callees;
    std::unordered_map<uint32_t, Sig> types;
    std::unordered_set<uint32_t> valueTypes, classes;
    bool scanned = false;

    Field FindField(mdToken token) const;
    Callee FindCallee(mdToken token) const;
    Sig FindType(mdToken token);
    void Scan();

public:
    Members(Metadata& m, const Runtime& r) : metadata(m), runtime(r) {}

    // These stay where they are.
    const Field& GetField(mdToken token);
    const Callee& GetCallee(mdToken token);
    const Sig& GetType(mdToken token); // empty if it can't be told

    const Sig& TypeOfNew(mdToken constructor);
    mdToken TokenOf(const Sig& type);
};
}
