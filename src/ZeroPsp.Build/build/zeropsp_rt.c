#include <stdint.h>
#include <stddef.h>

extern void sceKernelExitGame(void);

/*
 * Zero-GC bump allocator and NativeAOT-LLVM shadow-stack runtime for PSP.
 * Uses a 2 MiB static BSS heap and 8x 8 KiB shadow-stack slots (zeroed by crt0.s),
 * so at most 8 unmanaged-to-managed entries can be live at the same time.
 */
#define ZEROPSP_HEAP_SIZE (2u * 1024u * 1024u)
#define ZEROPSP_SHADOW_SLOT_SIZE (8u * 1024u)
#define ZEROPSP_SHADOW_SLOTS 8u

static uint8_t g_zeropsp_heap[ZEROPSP_HEAP_SIZE] __attribute__((aligned(16)));
static uint32_t g_zeropsp_heap_offset = 0u;
static uint8_t g_zeropsp_shadow_stacks[ZEROPSP_SHADOW_SLOTS * ZEROPSP_SHADOW_SLOT_SIZE] __attribute__((aligned(16)));
static volatile uint32_t g_zeropsp_shadow_slot_busy[ZEROPSP_SHADOW_SLOTS];

int32_t RhpExceptionThrown = 0;
int32_t RhpTrapThreadsFlags = 0;

static void *zeropsp_alloc_zeroed(uint32_t size)
{
    uint32_t aligned = (size + 7u) & ~7u;
    if (aligned < 8u)
    {
        aligned = 8u;
    }

    if (g_zeropsp_heap_offset + aligned > ZEROPSP_HEAP_SIZE)
    {
        /* Keep the first 512 KiB (long-lived app/Gu/Gum objects) intact and recycle the upper scratch region. */
        uint32_t reset_base = 512u * 1024u;
        g_zeropsp_heap_offset = (reset_base + aligned <= ZEROPSP_HEAP_SIZE) ? reset_base : 0u;
    }

    uint8_t *ptr = &g_zeropsp_heap[g_zeropsp_heap_offset];
    g_zeropsp_heap_offset += aligned;

    for (uint32_t i = 0u; i < aligned; i++)
    {
        ptr[i] = 0u;
    }

    return (void *)ptr;
}

/*
 * Each unmanaged-to-managed transition (UnmanagedCallersOnly entry: Program_Main, thread
 * entry points, kernel callbacks) owns one shadow-stack slot from entry until it returns.
 * Slots are claimed with an atomic test-and-set (MIPS LL/SC) because entries race across
 * preemptive PSP threads, and are released on return so short-lived callbacks and
 * restarted threads never run on a slot that a still-running entry (the main thread) owns.
 */
static void *zeropsp_acquire_shadow_stack(void)
{
    for (uint32_t slot = 0u; slot < ZEROPSP_SHADOW_SLOTS; slot++)
    {
        if (__sync_lock_test_and_set(&g_zeropsp_shadow_slot_busy[slot], 1u) == 0u)
        {
            return (void *)&g_zeropsp_shadow_stacks[slot * ZEROPSP_SHADOW_SLOT_SIZE];
        }
    }

    /* More concurrent managed entries than slots: fail fast rather than share a live shadow stack. */
    sceKernelExitGame();
    for (;;)
    {
    }
}

static void zeropsp_release_shadow_stack(const void *shadow_stack)
{
    uintptr_t base = (uintptr_t)&g_zeropsp_shadow_stacks[0];
    uintptr_t addr = (uintptr_t)shadow_stack;

    if (addr >= base && addr < base + sizeof(g_zeropsp_shadow_stacks))
    {
        uint32_t slot = (uint32_t)((addr - base) / ZEROPSP_SHADOW_SLOT_SIZE);
        __sync_lock_release(&g_zeropsp_shadow_slot_busy[slot]);
    }
}

/*
 * NativeAOT 32-bit MethodTable prefix:
 *   offset 0: uint32_t m_uFlags (lower 16 bits = component size for arrays/strings)
 *   offset 4: uint32_t m_uBaseSize
 */
typedef struct MethodTablePrefix
{
    uint32_t flags;
    uint32_t base_size;
} MethodTablePrefix;

/*
 * Note: Under NativeAOT-LLVM's WASM shadow-stack calling convention, managed helpers
 * receive the shadow-stack pointer in argument 0 and the MethodTable* in argument 1.
 */
void *RhpNewFast(void *shadow_stack, const MethodTablePrefix *mt)
{
    (void)shadow_stack;
    uint32_t size = (mt != (const MethodTablePrefix *)0 && mt->base_size >= 8u) ? mt->base_size : 16u;
    uint32_t *obj = (uint32_t *)zeropsp_alloc_zeroed(size);
    obj[0] = (uint32_t)(uintptr_t)mt;
    return (void *)obj;
}

void *RhpNewFinalizable(void *shadow_stack, const MethodTablePrefix *mt)
{
    return RhpNewFast(shadow_stack, mt);
}

void *RhpNewArray(void *shadow_stack, const MethodTablePrefix *mt, int32_t length)
{
    (void)shadow_stack;
    uint32_t count = length > 0 ? (uint32_t)length : 0u;
    uint32_t base_size = (mt != (const MethodTablePrefix *)0 && mt->base_size >= 8u) ? mt->base_size : 12u;
    uint32_t comp_size = (mt != (const MethodTablePrefix *)0) ? (mt->flags & 0xFFFFu) : 4u;
    uint32_t total = base_size + (count * comp_size);
    uint32_t *obj = (uint32_t *)zeropsp_alloc_zeroed(total);
    obj[0] = (uint32_t)(uintptr_t)mt;
    obj[1] = count;
    return (void *)obj;
}

void *RhpNewArrayFast(void *shadow_stack, const MethodTablePrefix *mt, int32_t length)
{
    return RhpNewArray(shadow_stack, mt, length);
}

void *RhpNewPtrArrayFast(void *shadow_stack, const MethodTablePrefix *mt, int32_t length)
{
    return RhpNewArray(shadow_stack, mt, length);
}

void *ZeroPsp_AllocString(const void *string_mt, int32_t length)
{
    uint32_t count = length > 0 ? (uint32_t)length : 0u;
    uint32_t total = 8u + ((count + 1u) * 2u);
    uint32_t *obj = (uint32_t *)zeropsp_alloc_zeroed(total);
    obj[0] = (uint32_t)(uintptr_t)string_mt;
    obj[1] = count;
    return (void *)obj;
}

void *ZeroPsp_Box(const MethodTablePrefix *mt, const void *data)
{
    uint32_t size = (mt != (const MethodTablePrefix *)0 && mt->base_size >= 8u) ? mt->base_size : 12u;
    uint8_t *obj = (uint8_t *)zeropsp_alloc_zeroed(size);
    *(uint32_t *)obj = (uint32_t)(uintptr_t)mt;
    if (data != (const void *)0 && size > 8u)
    {
        uint32_t payload = size - 8u;
        const uint8_t *src = (const uint8_t *)data;
        for (uint32_t i = 0u; i < payload; i++)
        {
            obj[4u + i] = src[i];
        }
    }
    return (void *)obj;
}

void RhpAssignRef(void **dst, void *val)
{
    *dst = val;
}

void RhpCheckedAssignRef(void **dst, void *val)
{
    *dst = val;
}

void RhpByRefAssignRef(void **dst, void **src)
{
    *dst = *src;
}

void RhpAssignRefAVLocation(void **dst, void *val)
{
    *dst = val;
}

void *RhpReversePInvoke(int32_t frame)
{
    (void)frame;
    return zeropsp_acquire_shadow_stack();
}

void RhpReversePInvokeReturn(void *shadow_stack)
{
    zeropsp_release_shadow_stack(shadow_stack);
}

void RhpPInvoke(void *frame)
{
    (void)frame;
}

void RhpPInvokeReturn(void *frame)
{
    (void)frame;
}

void RhpPushSparseVirtualUnwindFrame(void *shadow_stack, void *unwind_info, int32_t region)
{
    (void)shadow_stack;
    (void)unwind_info;
    (void)region;
}

void RhpPopSparseVirtualUnwindFrame(void)
{
}

void RhpPopUnwoundSparseVirtualFrames(void *shadow_stack)
{
    (void)shadow_stack;
}

void *RhpReversePInvokeAndPushSparseVirtualUnwindFrame(int32_t frame, void *unwind_info, int32_t region)
{
    (void)frame;
    (void)unwind_info;
    (void)region;
    return zeropsp_acquire_shadow_stack();
}

void RhpReversePInvokeReturnAndPopSparseVirtualUnwindFrame(void *shadow_stack)
{
    zeropsp_release_shadow_stack(shadow_stack);
}

void *RhpHandleExceptionWasmCatch(void *shadow_stack, int32_t region)
{
    (void)shadow_stack;
    (void)region;
    return (void *)0;
}

void RhpHandleUnhandledException(void *shadow_stack, void *ex)
{
    (void)shadow_stack;
    (void)ex;
    sceKernelExitGame();
    for (;;)
    {
    }
}

void RhpThrowEx(void *shadow_stack, void *ex)
{
    (void)shadow_stack;
    (void)ex;
    sceKernelExitGame();
    for (;;)
    {
    }
}

void RhpRethrow(void *shadow_stack, void *ex)
{
    (void)shadow_stack;
    (void)ex;
    sceKernelExitGame();
    for (;;)
    {
    }
}

void RhpFallbackFailFast(void)
{
    sceKernelExitGame();
    for (;;)
    {
    }
}

void *memcpy(void *dst, const void *src, size_t n)
{
    uint8_t *d = (uint8_t *)dst;
    const uint8_t *s = (const uint8_t *)src;
    for (size_t i = 0; i < n; i++)
    {
        d[i] = s[i];
    }
    return dst;
}

void *memmove(void *dst, const void *src, size_t n)
{
    uint8_t *d = (uint8_t *)dst;
    const uint8_t *s = (const uint8_t *)src;
    if (d < s)
    {
        for (size_t i = 0; i < n; i++)
        {
            d[i] = s[i];
        }
    }
    else if (d > s)
    {
        for (size_t i = n; i > 0; i--)
        {
            d[i - 1] = s[i - 1];
        }
    }
    return dst;
}

void *memset(void *dst, int c, size_t n)
{
    uint8_t *d = (uint8_t *)dst;
    uint8_t b = (uint8_t)c;
    for (size_t i = 0; i < n; i++)
    {
        d[i] = b;
    }
    return dst;
}
