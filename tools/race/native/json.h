// Builds one line of JSON.
#pragma once
#include "standard.h"

namespace race
{
class Json
{
    std::string text;
    bool empty = true;
    char end = '}';

    void Next()
    {
        if (!empty) text += ',';
        empty = false;
    }
    void Key(std::string_view name)
    {
        Next();
        Quote(name);
        text += ':';
    }
    void Quote(std::string_view value)
    {
        text += '"';
        for (unsigned char c : value)
        {
            char escaped[8];
            if (c == '"' || c == '\\') text += '\\', text += static_cast<char>(c);
            else if (c < 0x20) snprintf(escaped, sizeof(escaped), "\\u%04x", c), text += escaped;
            else text += static_cast<char>(c);
        }
        text += '"';
    }
    Json(char open, char close) : text(1, open), end(close) {}

public:
    Json() : Json('{', '}') {}
    static Json List() { return {'[', ']'}; }

    Json& Add(std::string_view name, std::string_view value) { return Key(name), Quote(value), *this; }
    Json& Add(std::string_view name, const char* value) { return Add(name, std::string_view(value)); }
    Json& Add(std::string_view name, bool value) { return Key(name), text += value ? "true" : "false", *this; }
    template <std::integral T> Json& Add(std::string_view name, T value) { return Key(name), text += std::to_string(value), *this; }
    Json& Add(std::string_view name, const Json& value) { return Key(name), text += value.Text(), *this; }
    Json& Add(const Json& item) { return Next(), text += item.Text(), *this; } // to a list
    static Json Null()
    {
        Json null;
        null.text = "null", null.end = 0;
        return null;
    }

    std::string Text() const { return end ? text + end : text; }
};
}
