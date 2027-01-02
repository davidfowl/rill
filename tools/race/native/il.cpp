#include "il.h"

namespace race
{
namespace
{
// From "Pop1+PopRef" and the like.
consteval uint8_t CountPops(std::string_view pops)
{
    uint8_t count = 0;
    for (size_t at = pops.find("Pop"); at != pops.npos; at = pops.find("Pop", at + 3)) count += pops.substr(at + 3, 1) != "0";
    return count;
}
consteval Push KindOfPush(std::string_view push)
{
    return push == "Push0" ? Push::Nothing : push == "PushI" ? Push::Int : push == "PushRef" ? Push::Object : push == "PushI8" ? Push::Int64
           : push == "PushR4" ? Push::Single : push == "PushR8" ? Push::Double : Push::Unknown;
}

#define InlineNone Operand::None
#define ShortInlineVar Operand::I1
#define InlineVar Operand::I2
#define ShortInlineI Operand::I1
#define InlineI Operand::I4
#define InlineI8 Operand::I8
#define ShortInlineR Operand::I4
#define InlineR Operand::I8
#define ShortInlineBrTarget Operand::Branch1
#define InlineBrTarget Operand::Branch4
#define InlineMethod Operand::I4
#define InlineField Operand::I4
#define InlineType Operand::I4
#define InlineString Operand::I4
#define InlineSig Operand::I4
#define InlineRVA Operand::I4
#define InlineTok Operand::I4
#define InlineSwitch Operand::Switch
#define NEXT Flow::Next
#define BREAK Flow::Break
#define CALL Flow::Call
#define RETURN Flow::Return
#define BRANCH Flow::Branch
#define COND_BRANCH Flow::CondBranch
#define THROW Flow::Throw
#define META Flow::Meta
constexpr auto infos = std::to_array<OpInfo>({
#define OPDEF(c, s, pop, push, args, type, l, s1, s2, flow) {CountPops(#pop), KindOfPush(#push), args, flow},
#include "opcode.def"
#undef OPDEF
});
#undef NEXT
#undef BREAK
#undef CALL
#undef RETURN
#undef BRANCH
#undef COND_BRANCH
#undef THROW
#undef META
static_assert(infos.size() == kOpCount);

constexpr uint16_t kFatHeader = 12, kSections = 8, kInitLocals = 0x10;
constexpr uint8_t kClauses = 1, kFatSection = 0x40, kMoreSections = 0x80;
constexpr uint32_t kFilter = 1;

uint16_t LongForm(uint16_t op)
{
    if (op == CEE_LEAVE_S) return CEE_LEAVE;
    if (op >= CEE_BR_S && op <= CEE_BLT_UN_S) return op - CEE_BR_S + CEE_BR;
    return op;
}
}

const OpInfo& Info(uint16_t op) { return infos[op]; }

int OperandSize(Operand o)
{
    switch (o)
    {
    case Operand::I1: case Operand::Branch1: return 1;
    case Operand::I2: return 2;
    case Operand::I4: case Operand::Branch4: return 4;
    case Operand::I8: return 8;
    default: return 0;
    }
}

bool IsBranch(uint16_t op) { return Info(op).operand == Operand::Branch1 || Info(op).operand == Operand::Branch4; }

uint16_t ReadOp(Reader& from)
{
    uint16_t op = from.Byte();
    if (op == 0xFE) op = 0x100 + from.Byte();
    return op < kOpCount && from.Good() ? op : static_cast<uint16_t>(kOpCount);
}

void AppendOp(Bytes& to, uint16_t op)
{
    if (op >= 0x100) to.push_back(0xFE);
    to.push_back(static_cast<uint8_t>(op));
}

std::optional<CodeSpan> CodeOf(ByteSpan body)
{
    Reader from(body);
    uint8_t first = from.Byte();
    bool fat = (first & 3) != 2;
    size_t size = first >> 2;
    if (fat)
    {
        size_t header = (from.Byte() >> 4) * 4;
        from.Take(2); // the stack
        size = from.Read<uint32_t>();
        from.Take(4); // the locals
        if (header < kFatHeader) return {};
        from.Take(header - kFatHeader);
    }
    ByteSpan code = from.Take(size);
    return from.Good() ? std::optional(CodeSpan{code, fat}) : std::nullopt;
}

int Method::IndexOf(uint32_t offset) const
{
    auto at = std::ranges::lower_bound(code, offset, {}, &Instruction::offset);
    return at != code.end() && at->offset == offset ? static_cast<int>(at - code.begin()) : -1;
}

std::optional<Method> Method::Read(ByteSpan body)
{
    std::optional<CodeSpan> il = CodeOf(body);
    if (!il || il->code.empty()) return {};
    Method m;
    bool sections = false;
    if (il->fat)
    {
        Reader header(body);
        uint16_t flags = header.Read<uint16_t>();
        m.maxStack = header.Read<uint16_t>();
        header.Take(4);
        m.locals = header.Read<uint32_t>();
        m.initLocals = flags & kInitLocals;
        sections = flags & kSections;
    }
    if (!m.ReadCode(Reader(il->code)) || !m.FindTargets()) return {};
    if (sections)
    {
        Reader rest(body);
        rest.Take(il->code.data() + il->code.size() - body.data());
        // Aligned as in the file, where the body is.
        rest.Take(-reinterpret_cast<uintptr_t>(rest.Rest().data()) & 3);
        if (!m.ReadClauses(rest)) return {};
    }
    return m;
}

bool Method::ReadCode(Reader from)
{
    while (!from.AtEnd())
    {
        Instruction i;
        i.offset = static_cast<uint32_t>(from.Position());
        i.op = ReadOp(from);
        if (i.op == kOpCount) return false;
        switch (Info(i.op).operand)
        {
        case Operand::None: break;
        case Operand::I1: i.operand = from.Byte(); break;
        case Operand::I2: i.operand = from.Read<uint16_t>(); break;
        case Operand::I4: i.operand = from.Read<uint32_t>(); break;
        case Operand::I8: i.operand = from.Read<uint64_t>(); break;
        case Operand::Branch1: i.operand = from.Read<int8_t>(), i.operand += from.Position(); break;
        case Operand::Branch4: i.operand = from.Read<int32_t>(), i.operand += from.Position(); break;
        case Operand::Switch:
        {
            Reader targets(from.Take(size_t(from.Read<uint32_t>()) * 4));
            while (!targets.AtEnd()) i.targets.push_back(static_cast<int>(from.Position() + targets.Read<int32_t>()));
        }
        }
        if (!from.Good()) return false;
        code.push_back(std::move(i));
    }
    Instruction end;
    end.op = CEE_NOP;
    end.offset = static_cast<uint32_t>(from.Position());
    code.push_back(end);
    return true;
}

// Until here they are offsets.
bool Method::FindTargets()
{
    for (Instruction& i : code)
    {
        if (IsBranch(i.op))
        {
            int target = IndexOf(static_cast<uint32_t>(i.operand));
            if (target < 0) return false;
            i.operand = target;
            i.op = LongForm(i.op);
        }
        for (int& t : i.targets)
            if ((t = IndexOf(t)) < 0) return false;
    }
    return true;
}

bool Method::ReadClauses(Reader from)
{
    for (bool more = true; more;)
    {
        uint32_t header = from.Read<uint32_t>();
        uint8_t kind = header & 0xFF;
        bool fat = kind & kFatSection;
        uint32_t bytes = fat ? header >> 8 : header >> 8 & 0xFF;
        if (!(kind & kClauses) || bytes < 4) return false;
        Reader section(from.Take(bytes - 4));
        for (uint32_t n = (bytes - 4) / (fat ? 24 : 12); n > 0; n--)
        {
            uint32_t flags, start, length, handler, handlerLength;
            if (fat)
            {
                flags = section.Read<uint32_t>(), start = section.Read<uint32_t>(), length = section.Read<uint32_t>();
                handler = section.Read<uint32_t>(), handlerLength = section.Read<uint32_t>();
            }
            else
            {
                flags = section.Read<uint16_t>(), start = section.Read<uint16_t>(), length = section.Byte();
                handler = section.Read<uint16_t>(), handlerLength = section.Byte();
            }
            uint32_t token = section.Read<uint32_t>();
            Clause c{flags, IndexOf(start), IndexOf(start + length), IndexOf(handler), IndexOf(handler + handlerLength), token};
            if (c.tryStart < 0 || c.tryEnd < 0 || c.handlerStart < 0 || c.handlerEnd < 0) return false;
            if (flags & kFilter)
            {
                int filter = IndexOf(token);
                if (filter < 0) return false;
                c.token = filter;
            }
            clauses.push_back(c);
        }
        if (!from.Good()) return false;
        more = kind & kMoreSections;
        from.Take(-reinterpret_cast<uintptr_t>(from.Rest().data()) & 3);
    }
    return true;
}

Bytes Method::Write()
{
    uint32_t at = static_cast<uint32_t>(entry.size());
    std::span<Instruction> all = std::span(code).first(code.size() - 1);
    for (Instruction& i : all)
    {
        i.newOffset = at;
        at += static_cast<uint32_t>(i.before.size() + (i.op >= 0x100 ? 2 : 1) + i.after.size());
        at += static_cast<uint32_t>(i.op == CEE_SWITCH ? 4 + 4 * i.targets.size() : OperandSize(Info(i.op).operand));
    }
    code.back().newOffset = at;

    Bytes to;
    Append<uint16_t>(to, kFatHeader / 4 << 12 | 3 | (initLocals ? kInitLocals : 0) | (clauses.empty() ? 0 : kSections));
    Append(to, maxStack);
    Append(to, at);
    Append(to, locals);
    to += entry;
    for (const Instruction& i : all)
    {
        to += i.before;
        AppendOp(to, i.op);
        uint32_t here = static_cast<uint32_t>(to.size()) - kFatHeader;
        switch (Info(i.op).operand)
        {
        case Operand::None: break;
        case Operand::I1: Append(to, static_cast<uint8_t>(i.operand)); break;
        case Operand::I2: Append(to, static_cast<uint16_t>(i.operand)); break;
        case Operand::I4: Append(to, static_cast<uint32_t>(i.operand)); break;
        case Operand::I8: Append(to, i.operand); break;
        case Operand::Branch1: break; // FindTargets left none
        case Operand::Branch4: Append(to, code[i.operand].newOffset - (here + 4)); break;
        case Operand::Switch:
            Append(to, static_cast<uint32_t>(i.targets.size()));
            here += static_cast<uint32_t>(4 + 4 * i.targets.size());
            for (int t : i.targets) Append(to, code[t].newOffset - here);
        }
        to += i.after;
    }
    if (clauses.empty()) return to;
    while (to.size() & 3) to.push_back(0);
    Append<uint32_t>(to, kFatSection | kClauses | static_cast<uint32_t>(4 + 24 * clauses.size()) << 8);
    for (const Clause& c : clauses)
    {
        auto place = [&](int start, int end)
        {
            Append(to, code[start].newOffset);
            Append(to, code[end].newOffset - code[start].newOffset);
        };
        Append(to, c.flags);
        place(c.tryStart, c.tryEnd);
        place(c.handlerStart, c.handlerEnd);
        Append(to, c.flags & kFilter ? code[c.token].newOffset : c.token);
    }
    return to;
}
}
