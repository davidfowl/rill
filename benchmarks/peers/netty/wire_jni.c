#include <jni.h>
#include <stddef.h>
#include "../matched/wire.h"

_Static_assert(sizeof(wire_state) == 32 && offsetof(wire_state, consumed) == 20 &&
               offsetof(wire_state, bytes) == 24 && offsetof(wire_state, flags) == 28, "wire_state layout");

JNIEXPORT jboolean JNICALL Java_MatchedPeer_step(JNIEnv *env, jclass type, jint kind, jobject state,
                                               jobject input, jint offset, jint length, jobject fixture) {
    (void)type;
    if (kind < WIRE_HTTP || kind > WIRE_WS || !state || !input || offset < 0 || length < 1 || length > 512)
        return JNI_FALSE;
    if ((*env)->GetDirectBufferCapacity(env, input) < (jlong)offset + length ||
        (*env)->GetDirectBufferCapacity(env, state) < 32 + (kind == WIRE_REDIS ? 1136 : 160))
        return JNI_FALSE;
    unsigned char *buf = (*env)->GetDirectBufferAddress(env, input);
    unsigned char *block = (*env)->GetDirectBufferAddress(env, state);
    if (!buf || !block || (uintptr_t)block % _Alignof(wire_state)) return JNI_FALSE;
    unsigned char *data = NULL;
    if (kind != WIRE_WS) {
        if (!fixture || (*env)->GetDirectBufferCapacity(env, fixture) != (kind == WIRE_HTTP ? 1048660 : 71000))
            return JNI_FALSE;
        data = (*env)->GetDirectBufferAddress(env, fixture);
        if (!data) return JNI_FALSE;
    }
    wire_step((wire_state *)block, kind, buf + offset, length, block + sizeof(wire_state), data);
    return JNI_TRUE;
}
