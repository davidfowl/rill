// The parsers get bytes that come from files, so they have to take anything.
// Each buffer is exactly as long as its contents, so that the sanitizer sees a step too far.
#include "test.h"
#include "../../native/emit.h"
#include "../../native/signatures.h"

#include <random>

using namespace race;

namespace
{
std::mt19937 dice(1);
size_t Roll(size_t sides) { return dice() % sides; }

struct Exact
{
    std::unique_ptr<uint8_t[]> bytes;
    size_t size;
    explicit Exact(const Bytes& from) : bytes(new uint8_t[from.size()]), size(from.size()) { std::ranges::copy(from, bytes.get()); }
    operator ByteSpan() const { return {bytes.get(), size}; }
};

Bytes Damaged(Bytes b)
{
    for (size_t n = Roll(4); n > 0 && !b.empty(); n--)
        switch (Roll(4))
        {
        case 0: b.resize(Roll(b.size() + 1)); break;
        case 1: b.insert(Roll(b.size() + 1), 1, static_cast<uint8_t>(Roll(256))); break;
        default: b[Roll(b.size())] = static_cast<uint8_t>(Roll(3) ? Roll(0x46) : Roll(256));
        }
    return b;
}

Sig RandomType(int depth)
{
    static constexpr std::array<uint8_t, 4> simple{ELEMENT_TYPE_I4, ELEMENT_TYPE_OBJECT, ELEMENT_TYPE_STRING, ELEMENT_TYPE_R8};
    Sig s;
    if (depth > 4) return Sig{simple[Roll(4)]};
    switch (Roll(8))
    {
    case 0: return Sig{ELEMENT_TYPE_SZARRAY} + RandomType(depth + 1);
    case 1: return Sig{ELEMENT_TYPE_PTR} + RandomType(depth + 1);
    case 2: s = {ELEMENT_TYPE_VALUETYPE}, AppendCompressed(s, static_cast<uint32_t>(Roll(1 << 20))); return s;
    case 3:
        s = {ELEMENT_TYPE_GENERICINST, ELEMENT_TYPE_CLASS}, AppendCompressed(s, static_cast<uint32_t>(Roll(1 << 10)));
        s += {2}, s += RandomType(depth + 1), s += RandomType(depth + 1);
        return s;
    case 4: return Sig{ELEMENT_TYPE_ARRAY} + RandomType(depth + 1) + Sig{2, 1, 5, 2, 0, 0};
    case 5: return {ELEMENT_TYPE_VAR, static_cast<uint8_t>(Roll(3))};
    case 6: return Sig{ELEMENT_TYPE_FNPTR, 0, 1, ELEMENT_TYPE_VOID} + RandomType(depth + 1);
    default: return Sig{simple[Roll(4)]};
    }
}

void Signatures()
{
    const std::vector<Sig> generics{kInt32, kObject};
    size_t read = 0;
    for (int i = 0; i < 300000; i++)
    {
        Bytes whole{IMAGE_CEE_CS_CALLCONV_HASTHIS, 2};
        whole += RandomType(0) + RandomType(0) + RandomType(0);
        auto good = ReadMethodSig(Exact(whole));
        CHECK(good && good->parameters.size() == 2 && Bytes{IMAGE_CEE_CS_CALLCONV_HASTHIS, 2} + good->result + good->parameters[0] + good->parameters[1] == whole);

        Exact bad(Damaged(whole));
        if (auto sig = ReadMethodSig(bad, {generics, generics}))
        {
            read++;
            CHECK(!sig->result.empty());
            for (const Sig& p : sig->parameters) CHECK(!p.empty() && SizeOf(p) >= 0);
        }
        ReadFieldSig(bad, {generics, {}});
        ReadLocalsSig(bad);
        ReadInstance(ByteSpan(bad).subspan(std::min<size_t>(bad.size, 2)));
        VisitTypes(ByteSpan(bad), [](mdToken, bool) {});
    }
    CHECK(read > 1000);
}

// A type can't be inside more types than the thread's stack has room for.
void DeepSignatures()
{
    for (uint8_t nest : {ELEMENT_TYPE_SZARRAY, ELEMENT_TYPE_FNPTR, ELEMENT_TYPE_CMOD_OPT, ELEMENT_TYPE_GENERICINST})
    {
        Bytes s(1000000, nest);
        CHECK(!ReadMethodSig(Exact(Bytes{0, 0} + s)));
        VisitTypes(ByteSpan(Exact(Bytes{IMAGE_CEE_CS_CALLCONV_FIELD} + s)), [](mdToken, bool) {});
    }
    // Nor can there be more of them than bytes.
    CHECK(!ReadMethodSig(Exact(Bytes{0, 0xDF, 0xFF, 0xFF, 0xFF, 1, 1, 1})));
    CHECK(ReadLocalsSig(Exact(Bytes{7, 0xDF, 0xFF, 0xFF, 0xFF, 8, 8})).size() <= 3);
}

Bytes RandomBody()
{
    Bytes code;
    size_t count = 4 + Roll(30);
    for (size_t i = 0; i < count; i++)
        switch (Roll(6))
        {
        case 0: Emit(code, CEE_NOP); break;
        case 1: EmitToken(code, CEE_CALL, 0x0A000001); break;
        case 2: Emit(code, CEE_BR_S), code.push_back(0); break;
        case 3: EmitToken(code, CEE_BR, 0); break;
        case 4: Emit(code, CEE_SWITCH), Append<uint32_t>(code, 2), Append<uint32_t>(code, 0), Append<uint32_t>(code, 0); break;
        case 5: EmitVariable(code, CEE_LDARG, 1); break;
        }
    Emit(code, CEE_RET);
    Bytes body;
    Append<uint16_t>(body, 0x301B), Append<uint16_t>(body, 8), Append(body, static_cast<uint32_t>(code.size())), Append<uint32_t>(body, 0);
    body += code;
    while (body.size() & 3) body.push_back(0);
    body += {0x01, 16, 0, 0};
    Append<uint16_t>(body, 2), Append<uint16_t>(body, 0), body.push_back(0), Append<uint16_t>(body, 0), body.push_back(0), Append<uint32_t>(body, 0);
    return body;
}

void Bodies()
{
    size_t read = 0;
    for (int i = 0; i < 200000; i++)
    {
        Bytes whole = RandomBody();
        CHECK(Method::Read(Exact(whole)));
        auto m = Method::Read(Exact(Damaged(whole)));
        if (!m) continue;
        read++;
        // What was read can be written, and is the same when it's read again.
        size_t at = Roll(m->code.size());
        m->code[at].before = {0, 0, 0};
        auto again = Method::Read(Exact(m->Write()));
        CHECK(again && again->clauses.size() == m->clauses.size());
        CHECK(again->code.size() == m->code.size() + (at + 1 < m->code.size() ? 3 : 0));
    }
    CHECK(read > 1000);
}

void Names()
{
    const std::basic_string<WCHAR> pair{static_cast<WCHAR>(0xD83D), static_cast<WCHAR>(0xDE00)}, half{'a', static_cast<WCHAR>(0xD83D), 'b'};
    CHECK(Utf8(pair) == "\xF0\x9F\x98\x80");
    CHECK(Wide("\xF0\x9F\x98\x80") == pair);
    CHECK(Utf8(half) == "a\xEF\xBF\xBD" "b");
    CHECK(Utf8(Wide("Gr\xC3\xB6\xC3\x9F" "e\xE2\x82\xAC")) == "Gr\xC3\xB6\xC3\x9F" "e\xE2\x82\xAC");
    std::string longName(5000, 'x');
    int calls = 0;
    auto get = [&](WCHAR* to, ULONG size, ULONG* length)
    {
        calls++;
        *length = 5001;
        size_t count = std::min<size_t>(size - 1, longName.size());
        std::fill_n(to, count, static_cast<WCHAR>('x'));
        to[count] = 0;
        return true;
    };
    CHECK(ReadName(get) == longName && calls == 2);
}
}

int main(int count, char** arguments)
{
    return RunTest({{"signatures", Signatures}, {"deep-signatures", DeepSignatures}, {"bodies", Bodies}, {"names", Names}}, count, arguments);
}
