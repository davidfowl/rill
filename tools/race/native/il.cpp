#include "il.h"

namespace race
{
namespace
{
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
const OpInfo infos[] = {
#define OPDEF(c, s, pop, push, args, type, l, s1, s2, flow) {#pop, #push, args, flow},
#include "opcode.def"
#undef OPDEF
};
#undef NEXT
#undef BREAK
#undef CALL
#undef RETURN
#undef BRANCH
#undef COND_BRANCH
#undef THROW
#undef META

template <class T> T Load(const uint8_t* at)
{
    T value;
    memcpy(&value, at, sizeof(T));
    return value;
}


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

void Append16(Bytes& to, uint16_t v) { to.append(reinterpret_cast<uint8_t*>(&v), 2); }
void Append32(Bytes& to, uint32_t v) { to.append(reinterpret_cast<uint8_t*>(&v), 4); }
void Append64(Bytes& to, uint64_t v) { to.append(reinterpret_cast<uint8_t*>(&v), 8); }

void AppendOp(Bytes& to, uint16_t op)
{
    if (op >= 0x100) to.push_back(0xFE);
    to.push_back(static_cast<uint8_t>(op));
}

void AppendCompressed(Bytes& to, uint32_t v)
{
    if (v < 0x80) to.push_back(v);
    else if (v < 0x4000) { to.push_back(0x80 | v >> 8); to.push_back(v & 0xFF); }
    else { to.push_back(0xC0 | v >> 24); to.push_back(v >> 16 & 0xFF); to.push_back(v >> 8 & 0xFF); to.push_back(v & 0xFF); }
}

int Method::IndexOf(uint32_t offset) const
{
    auto at = std::lower_bound(code.begin(), code.end(), offset,
                               [](const Instruction& i, uint32_t o) { return i.offset < o; });
    return at != code.end() && at->offset == offset ? static_cast<int>(at - code.begin()) : -1;
}

const uint8_t* CodeOf(const uint8_t* body, size_t length, uint32_t& size)
{
    bool small = length > 0 && (body[0] & 3) == 2;
    if (!small && length < 12) return nullptr;
    size_t header = small ? 1 : (body[1] >> 4) * 4;
    size = small ? body[0] >> 2 : Load<uint32_t>(body + 4);
    return header <= length && size <= length - header ? body + header : nullptr;
}

bool Method::Read(const uint8_t* body, size_t length)
{
    uint32_t size;
    const uint8_t* il = CodeOf(body, length, size);
    if (!il || size == 0) return false;
    bool sections = false;
    if ((body[0] & 3) != 2)
    {
        uint16_t flags = Load<uint16_t>(body);
        maxStack = Load<uint16_t>(body + 2);
        locals = Load<uint32_t>(body + 8);
        initLocals = flags & 0x10;
        sections = flags & 8;
    }

    for (uint32_t at = 0; at < size;)
    {
        Instruction i;
        i.offset = at;
        i.op = il[at++];
        if (i.op == 0xFE)
        {
            if (at >= size) return false;
            i.op = 0x100 + il[at++];
        }
        if (i.op >= kOpCount) return false;
        Operand kind = infos[i.op].operand;
        if (kind == Operand::Switch)
        {
            if (size - at < 4) return false;
            uint32_t count = Load<uint32_t>(il + at);
            at += 4;
            if (count > (size - at) / 4) return false;
            for (uint32_t n = 0; n < count; n++) i.targets.push_back(at + count * 4 + Load<int32_t>(il + at + n * 4));
            at += count * 4;
        }
        else
        {
            int bytes = OperandSize(kind);
            if (size - at < static_cast<uint32_t>(bytes)) return false;
            memcpy(&i.operand, il + at, bytes);
            if (kind == Operand::Branch1) i.operand = at + 1 + static_cast<int8_t>(il[at]);
            if (kind == Operand::Branch4) i.operand = at + 4 + Load<int32_t>(il + at);
            at += bytes;
        }
        code.push_back(std::move(i));
    }
    Instruction end;
    end.op = CEE_NOP;
    end.offset = size;
    code.push_back(end);

    for (Instruction& i : code)
    {
        Operand kind = infos[i.op].operand;
        if (kind == Operand::Branch1 || kind == Operand::Branch4)
        {
            int target = IndexOf(static_cast<uint32_t>(i.operand));
            if (target < 0) return false;
            i.operand = target;
            i.op = LongForm(i.op);
        }
        for (int& t : i.targets)
            if ((t = IndexOf(t)) < 0) return false;
    }

    const uint8_t* section = il + size;
    while (sections)
    {
        // Aligned as in the file, where the body is.
        section = reinterpret_cast<const uint8_t*>((reinterpret_cast<uintptr_t>(section) + 3) & ~uintptr_t(3));
        const uint8_t* bodyEnd = body + length;
        if (section > bodyEnd || bodyEnd - section < 4) return false;
        uint8_t kind = section[0];
        bool fat = kind & 0x40;
        uint32_t bytes = fat ? Load<uint32_t>(section) >> 8 : section[1];
        if (!(kind & 1) || bytes < 4 || bytes > static_cast<size_t>(bodyEnd - section)) return false;
        const uint8_t* at = section + 4;
        for (uint32_t n = (bytes - 4) / (fat ? 24 : 12); n > 0; n--, at += fat ? 24 : 12)
        {
            uint32_t f[6];
            if (fat) memcpy(f, at, 24);
            else
            {
                f[0] = Load<uint16_t>(at);
                f[1] = Load<uint16_t>(at + 2);
                f[2] = at[4];
                f[3] = Load<uint16_t>(at + 5);
                f[4] = at[7];
                f[5] = Load<uint32_t>(at + 8);
            }
            Clause c{f[0], IndexOf(f[1]), IndexOf(f[1] + f[2]), IndexOf(f[3]), IndexOf(f[3] + f[4]), f[5]};
            if (c.flags & 1)
            {
                int filter = IndexOf(f[5]);
                if (filter < 0) return false;
                c.token = filter;
            }
            if (c.tryStart < 0 || c.tryEnd < 0 || c.handlerStart < 0 || c.handlerEnd < 0) return false;
            clauses.push_back(c);
        }
        sections = kind & 0x80;
        section += bytes;
    }
    return true;
}

Bytes Method::Write()
{
    uint32_t at = entry.size();
    for (Instruction& i : code)
    {
        i.newOffset = at;
        if (&i == &code.back()) break;
        at += i.before.size() + (i.op >= 0x100 ? 2 : 1) + i.after.size();
        at += i.op == CEE_SWITCH ? 4 + 4 * i.targets.size() : OperandSize(infos[i.op].operand);
    }

    Bytes to;
    Append16(to, 0x3003 | (initLocals ? 0x10 : 0) | (clauses.empty() ? 0 : 8));
    Append16(to, maxStack);
    Append32(to, at);
    Append32(to, locals);
    to += entry;
    for (Instruction& i : code)
    {
        if (&i == &code.back()) break;
        to += i.before;
        AppendOp(to, i.op);
        uint32_t next = to.size() - 12;
        switch (infos[i.op].operand)
        {
        case Operand::Switch:
            Append32(to, i.targets.size());
            next += 4 + 4 * i.targets.size();
            for (int t : i.targets) Append32(to, code[t].newOffset - next);
            break;
        case Operand::Branch4:
            Append32(to, code[i.operand].newOffset - (next + 4));
            break;
        default:
            to.append(reinterpret_cast<uint8_t*>(&i.operand), OperandSize(infos[i.op].operand));
        }
        to += i.after;
    }
    if (!clauses.empty())
    {
        while (to.size() & 3) to.push_back(0);
        Append32(to, 0x41 | static_cast<uint32_t>(4 + 24 * clauses.size()) << 8);
        for (Clause& c : clauses)
        {
            Append32(to, c.flags);
            Append32(to, code[c.tryStart].newOffset);
            Append32(to, code[c.tryEnd].newOffset - code[c.tryStart].newOffset);
            Append32(to, code[c.handlerStart].newOffset);
            Append32(to, code[c.handlerEnd].newOffset - code[c.handlerStart].newOffset);
            Append32(to, c.flags & 1 ? code[c.token].newOffset : c.token);
        }
    }
    return to;
}

// ------------------------------------------------------------- signatures --

uint32_t ReadCompressed(const uint8_t*& at)
{
    uint32_t b = *at++;
    if (!(b & 0x80)) return b;
    if (!(b & 0x40)) return (b & 0x3F) << 8 | *at++;
    uint32_t v = (b & 0x1F) << 24 | at[0] << 16 | at[1] << 8 | at[2];
    at += 3;
    return v;
}

void SkipType(const uint8_t*& at)
{
    Bytes ignored;
    CopyType(at, ignored, nullptr, nullptr);
}

namespace
{
void CopyMethod(const uint8_t*& at, Bytes& to, const std::vector<Sig>* type, const std::vector<Sig>* method)
{
    uint8_t convention = *at++;
    to.push_back(convention);
    if (convention & 0x10) AppendCompressed(to, ReadCompressed(at));
    uint32_t count = ReadCompressed(at);
    AppendCompressed(to, count);
    for (uint32_t i = 0; i <= count; i++)
    {
        if (*at == ELEMENT_TYPE_SENTINEL) to.push_back(*at++);
        CopyType(at, to, type, method);
    }
}
}

void CopyType(const uint8_t*& at, Bytes& to, const std::vector<Sig>* type, const std::vector<Sig>* method)
{
    while (*at == ELEMENT_TYPE_CMOD_REQD || *at == ELEMENT_TYPE_CMOD_OPT)
    {
        at++;
        ReadCompressed(at);
    }
    uint8_t e = *at++;
    switch (e)
    {
    case ELEMENT_TYPE_PTR: case ELEMENT_TYPE_BYREF: case ELEMENT_TYPE_SZARRAY: case ELEMENT_TYPE_PINNED:
        to.push_back(e);
        CopyType(at, to, type, method);
        break;
    case ELEMENT_TYPE_VALUETYPE: case ELEMENT_TYPE_CLASS:
        to.push_back(e);
        AppendCompressed(to, ReadCompressed(at));
        break;
    case ELEMENT_TYPE_VAR: case ELEMENT_TYPE_MVAR:
    {
        uint32_t n = ReadCompressed(at);
        const std::vector<Sig>* with = e == ELEMENT_TYPE_VAR ? type : method;
        if (with && n < with->size()) to += (*with)[n];
        else
        {
            to.push_back(e);
            AppendCompressed(to, n);
        }
        break;
    }
    case ELEMENT_TYPE_ARRAY:
        to.push_back(e);
        CopyType(at, to, type, method);
        AppendCompressed(to, ReadCompressed(at)); // rank
        for (int list = 0; list < 2; list++)      // sizes, lower bounds
        {
            uint32_t n = ReadCompressed(at);
            AppendCompressed(to, n);
            while (n--) AppendCompressed(to, ReadCompressed(at));
        }
        break;
    case ELEMENT_TYPE_GENERICINST:
    {
        to.push_back(e);
        to.push_back(*at++);
        AppendCompressed(to, ReadCompressed(at));
        uint32_t n = ReadCompressed(at);
        AppendCompressed(to, n);
        while (n--) CopyType(at, to, type, method);
        break;
    }
    case ELEMENT_TYPE_FNPTR:
        to.push_back(e);
        CopyMethod(at, to, type, method);
        break;
    default:
        to.push_back(e);
    }
}

bool ReadMethodSig(const uint8_t* at, size_t size, MethodSig& to, const std::vector<Sig>* type, const std::vector<Sig>* method)
{
    if (size < 3) return false;
    to.convention = *at++;
    if (to.convention & 0x10) to.generic = ReadCompressed(at);
    uint32_t count = ReadCompressed(at);
    CopyType(at, to.result, type, method);
    for (uint32_t i = 0; i < count; i++)
    {
        if (*at == ELEMENT_TYPE_SENTINEL) at++;
        Sig p;
        CopyType(at, p, type, method);
        to.parameters.push_back(std::move(p));
    }
    return true;
}

bool IsStruct(const Sig& s)
{
    if (s.empty()) return false;
    return s[0] == ELEMENT_TYPE_VALUETYPE || s[0] == ELEMENT_TYPE_VAR || s[0] == ELEMENT_TYPE_MVAR ||
           s[0] == ELEMENT_TYPE_TYPEDBYREF || (s[0] == ELEMENT_TYPE_GENERICINST && s[1] == ELEMENT_TYPE_VALUETYPE);
}

bool IsReference(const Sig& s)
{
    if (s.empty()) return false;
    switch (s[0])
    {
    case ELEMENT_TYPE_CLASS: case ELEMENT_TYPE_OBJECT: case ELEMENT_TYPE_STRING: case ELEMENT_TYPE_SZARRAY: case ELEMENT_TYPE_ARRAY:
        return true;
    case ELEMENT_TYPE_GENERICINST: return s[1] == ELEMENT_TYPE_CLASS;
    default: return false;
    }
}

bool IsAddress(const Sig& s)
{
    return !s.empty() && (s[0] == ELEMENT_TYPE_BYREF || s[0] == ELEMENT_TYPE_PTR);
}

int SizeOf(const Sig& s)
{
    if (s.empty()) return 0;
    switch (s[0])
    {
    case ELEMENT_TYPE_BOOLEAN: case ELEMENT_TYPE_I1: case ELEMENT_TYPE_U1: return 1;
    case ELEMENT_TYPE_CHAR: case ELEMENT_TYPE_I2: case ELEMENT_TYPE_U2: return 2;
    case ELEMENT_TYPE_I4: case ELEMENT_TYPE_U4: case ELEMENT_TYPE_R4: return 4;
    case ELEMENT_TYPE_I8: case ELEMENT_TYPE_U8: case ELEMENT_TYPE_R8: case ELEMENT_TYPE_I: case ELEMENT_TYPE_U:
    case ELEMENT_TYPE_PTR: case ELEMENT_TYPE_BYREF: case ELEMENT_TYPE_FNPTR: return 8;
    default: return IsReference(s) ? 8 : 0;
    }
}
}
