// Linux diagnostic. Capture errno inside a single ordinary P/Invoke.
// Managed spans limit count to INT_MAX. The OS can only return a smaller
// nonnegative length, so negative values are available for errors.
#include <errno.h>
#include <stdint.h>
#include <sys/socket.h>

int rill_recv(intptr_t fd, void *bytes, size_t count, int flags)
{
    ssize_t n = recv((int)fd, bytes, count, flags);
    return n < 0 ? -errno : (int)n;
}

int rill_send(intptr_t fd, const void *bytes, size_t count, int flags)
{
    ssize_t n = send((int)fd, bytes, count, flags);
    return n < 0 ? -errno : (int)n;
}
