// Strings of bytes, and a reader of them that can't go past the end.
//
// Metadata and IL come from the program's files, which may be damaged or made
// to confuse tools. So everything in them is read with a Reader: after something
// that isn't there it gives zeroes, and says so in the end.
#pragma once
#include "standard.h"

namespace race
{
// The standard library only promises strings of characters.
struct ByteTraits
{
    using char_type = uint8_t;
    using int_type = int;
    using off_type = std::streamoff;
    using pos_type = std::streampos;
    using state_type = std::mbstate_t;
    using comparison_category = std::strong_ordering;
    static constexpr void assign(uint8_t& to, const uint8_t& from) { to = from; }
    static uint8_t* assign(uint8_t* to, size_t n, uint8_t b) { return n ? static_cast<uint8_t*>(memset(to, b, n)) : to; }
    static constexpr bool eq(uint8_t a, uint8_t b) { return a == b; }
    static constexpr bool lt(uint8_t a, uint8_t b) { return a < b; }
    static int compare(const uint8_t* a, const uint8_t* b, size_t n) { return n ? memcmp(a, b, n) : 0; }
    static size_t length(const uint8_t* s) { return strlen(reinterpret_cast<const char*>(s)); }
    static const uint8_t* find(const uint8_t* s, size_t n, const uint8_t& b) { return n ? static_cast<const uint8_t*>(memchr(s, b, n)) : nullptr; }
    static uint8_t* move(uint8_t* to, const uint8_t* from, size_t n) { return n ? static_cast<uint8_t*>(memmove(to, from, n)) : to; }
    static uint8_t* copy(uint8_t* to, const uint8_t* from, size_t n) { return n ? static_cast<uint8_t*>(memcpy(to, from, n)) : to; }
    static constexpr int to_int_type(uint8_t b) { return b; }
    static constexpr uint8_t to_char_type(int i) { return static_cast<uint8_t>(i); }
    static constexpr bool eq_int_type(int a, int b) { return a == b; }
    static constexpr int eof() { return -1; }
    static constexpr int not_eof(int i) { return i == -1 ? 0 : i; }
};
using Bytes = std::basic_string<uint8_t, ByteTraits>;
using ByteSpan = std::span<const uint8_t>;

template <class T> void Append(Bytes& to, T value)
{
    auto bytes = std::bit_cast<std::array<uint8_t, sizeof(T)>>(value);
    to.append(bytes.data(), bytes.size());
}
void AppendCompressed(Bytes& to, uint32_t value); // as in signatures

class Reader
{
    ByteSpan bytes;
    size_t at = 0;
    bool good = true;

public:
    explicit Reader(ByteSpan from) : bytes(from) {}

    bool Good() const { return good; } // it was all there
    bool AtEnd() const { return at == bytes.size(); }
    size_t Position() const { return at; }
    ByteSpan Rest() const { return bytes.subspan(at); }
    uint8_t Peek() const { return at < bytes.size() ? bytes[at] : 0; }

    // Nothing if that many aren't left.
    ByteSpan Take(size_t count)
    {
        if (count > bytes.size() - at)
        {
            at = bytes.size();
            good = false;
            return {};
        }
        at += count;
        return bytes.subspan(at - count, count);
    }
    template <class T> T Read()
    {
        ByteSpan from = Take(sizeof(T));
        std::array<uint8_t, sizeof(T)> value{};
        std::ranges::copy(from, value.begin());
        return std::bit_cast<T>(value);
    }
    uint8_t Byte() { return Read<uint8_t>(); }
    uint32_t Compressed();
    bool Skip(uint8_t expected) // if it's next
    {
        bool is = at < bytes.size() && bytes[at] == expected;
        at += is;
        return is;
    }
};
}
