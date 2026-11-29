#include <atomic>

namespace { std::atomic<int> worker_threads{4}; }

#ifdef _WIN32
#define SONABAR_EXPORT __declspec(dllexport)
#else
#define SONABAR_EXPORT __attribute__((visibility("default")))
#endif

extern "C" SONABAR_EXPORT int sonabar_parakeet_get_threads() {
    return worker_threads.load(std::memory_order_relaxed);
}

extern "C" SONABAR_EXPORT int sonabar_parakeet_set_threads(int count) {
    if (count < 1 || count > 64) return -1;
    worker_threads.store(count, std::memory_order_relaxed);
    return count;
}
