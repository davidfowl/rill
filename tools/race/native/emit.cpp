#include "emit.h"

namespace race
{
mdSignature HookCalls::Define(std::span<const Arg> kinds)
{
    Bytes s{IMAGE_CEE_CS_CALLCONV_DEFAULT};
    AppendCompressed(s, static_cast<uint32_t>(kinds.size()));
    s.push_back(ELEMENT_TYPE_VOID);
    for (Arg kind : kinds)
        switch (kind)
        {
        case Arg::Object: s.push_back(ELEMENT_TYPE_OBJECT); break;
        case Arg::Address: s += {ELEMENT_TYPE_BYREF, ELEMENT_TYPE_U1}; break;
        case Arg::Int: s.push_back(ELEMENT_TYPE_I4); break;
        case Arg::Word: s.push_back(ELEMENT_TYPE_I); break;
        }
    return metadata.AddSignature(s);
}
}
