#define _GNU_SOURCE

#include <dlfcn.h>
#include <fcntl.h>
#include <limits.h>
#include <pthread.h>
#include <stdarg.h>
#include <stdlib.h>
#include <string.h>
#include <sys/types.h>
#include <unistd.h>

static pthread_mutex_t lock = PTHREAD_MUTEX_INITIALIZER;
static int lentCard = -1;
static char lentPath[PATH_MAX];

__attribute__((visibility("default"))) void ixen_drm_share_lend(int card, const char* path)
{
    pthread_mutex_lock(&lock);

    lentCard = -1;
    lentPath[0] = 0;

    if (card >= 0 && path != NULL && realpath(path, lentPath) != NULL)
    {
        lentCard = card;
    }

    pthread_mutex_unlock(&lock);
}

static int Borrow(const char* path)
{
    if (path == NULL || strncmp(path, "/dev/dri/", 9) != 0)
    {
        return -1;
    }

    char wanted[PATH_MAX];

    if (realpath(path, wanted) == NULL)
    {
        return -1;
    }

    int borrowed = -1;

    pthread_mutex_lock(&lock);

    if (lentCard >= 0 && strcmp(wanted, lentPath) == 0)
    {
        borrowed = fcntl(lentCard, F_DUPFD_CLOEXEC, 0);
    }

    pthread_mutex_unlock(&lock);

    return borrowed;
}

static mode_t ModeOf(int flags, va_list arguments)
{
    return (flags & (O_CREAT | O_TMPFILE)) != 0 ? (mode_t)va_arg(arguments, int) : 0;
}

static int RealOpenAt(int directory, const char* path, int flags, mode_t mode)
{
    static int (*real)(int, const char*, int, ...) = NULL;

    if (real == NULL)
    {
        real = (int (*)(int, const char*, int, ...))dlsym(RTLD_NEXT, "openat");
    }

    return real(directory, path, flags, mode);
}

static int Open(int directory, const char* path, int flags, mode_t mode)
{
    int borrowed = Borrow(path);

    return borrowed >= 0 ? borrowed : RealOpenAt(directory, path, flags, mode);
}

__attribute__((visibility("default"))) int openat(int directory, const char* path, int flags, ...)
{
    va_list arguments;

    va_start(arguments, flags);
    mode_t mode = ModeOf(flags, arguments);
    va_end(arguments);

    return Open(directory, path, flags, mode);
}

__attribute__((visibility("default"))) int openat64(int directory, const char* path, int flags, ...)
{
    va_list arguments;

    va_start(arguments, flags);
    mode_t mode = ModeOf(flags, arguments);
    va_end(arguments);

    return Open(directory, path, flags, mode);
}

__attribute__((visibility("default"))) int open(const char* path, int flags, ...)
{
    va_list arguments;

    va_start(arguments, flags);
    mode_t mode = ModeOf(flags, arguments);
    va_end(arguments);

    return Open(AT_FDCWD, path, flags, mode);
}

__attribute__((visibility("default"))) int open64(const char* path, int flags, ...)
{
    va_list arguments;

    va_start(arguments, flags);
    mode_t mode = ModeOf(flags, arguments);
    va_end(arguments);

    return Open(AT_FDCWD, path, flags, mode);
}

__attribute__((visibility("default"))) int __open_2(const char* path, int flags)
{
    return Open(AT_FDCWD, path, flags, 0);
}

__attribute__((visibility("default"))) int __open64_2(const char* path, int flags)
{
    return Open(AT_FDCWD, path, flags, 0);
}

__attribute__((visibility("default"))) int __openat_2(int directory, const char* path, int flags)
{
    return Open(directory, path, flags, 0);
}

__attribute__((visibility("default"))) int __openat64_2(int directory, const char* path, int flags)
{
    return Open(directory, path, flags, 0);
}
