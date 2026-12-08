#include <stdint.h>
#include <stddef.h>

extern void sceKernelExitGame(void);

/*
 * Private import stubs for the syscalls the runtime itself needs to report a fatal error. They use their own symbol
 * names, so they neither depend on nor clash with the stubs generated from an application's [PspImport] bindings.
 * The module loader patches each "jr $ra; nop" stub into a syscall through its .lib.stub entry, exactly like the
 * generated stubs (NID = first four bytes of SHA-1 of the function name, little-endian). Linker garbage collection
 * drops them, and the imports they add, from applications that never reach a fatal path.
 */
__asm__(
    "    .set push\n"
    "    .set noreorder\n"
    "    .section .rodata.sceResident.zeropsp_rt.StdioForUser,\"a\",@progbits\n"
    "__zeropsp_rt_lib_StdioForUser:\n"
    "    .asciz \"StdioForUser\"\n"
    "    .section .rodata.sceResident.zeropsp_rt.IoFileMgrForUser,\"a\",@progbits\n"
    "__zeropsp_rt_lib_IoFileMgrForUser:\n"
    "    .asciz \"IoFileMgrForUser\"\n"
    "\n"
    "    .section .sceStub.text.zeropsp_rt.sceKernelStderr,\"ax\",@progbits\n"
    "    .p2align 2\n"
    "    .globl __zeropsp_rt_sceKernelStderr\n"
    "    .hidden __zeropsp_rt_sceKernelStderr\n"
    "    .type __zeropsp_rt_sceKernelStderr, @function\n"
    "    .reloc ., R_MIPS_NONE, __zeropsp_rt_stub_sceKernelStderr\n"
    "__zeropsp_rt_sceKernelStderr:\n"
    "    jr $ra\n"
    "    nop\n"
    "    .section .rodata.sceNid.zeropsp_rt.sceKernelStderr,\"a\",@progbits\n"
    "    .p2align 2\n"
    "__zeropsp_rt_nid_sceKernelStderr:\n"
    "    .word 0xF78BA90A\n"
    "    .section .lib.stub.zeropsp_rt.sceKernelStderr,\"a\",@progbits\n"
    "    .p2align 2\n"
    "__zeropsp_rt_stub_sceKernelStderr:\n"
    "    .word __zeropsp_rt_lib_StdioForUser\n"
    "    .hword 0x0000\n"
    "    .hword 0x4001\n"
    "    .byte 5\n"
    "    .byte 0\n"
    "    .hword 1\n"
    "    .word __zeropsp_rt_nid_sceKernelStderr\n"
    "    .word __zeropsp_rt_sceKernelStderr\n"
    "\n"
    "    .section .sceStub.text.zeropsp_rt.sceIoWrite,\"ax\",@progbits\n"
    "    .p2align 2\n"
    "    .globl __zeropsp_rt_sceIoWrite\n"
    "    .hidden __zeropsp_rt_sceIoWrite\n"
    "    .type __zeropsp_rt_sceIoWrite, @function\n"
    "    .reloc ., R_MIPS_NONE, __zeropsp_rt_stub_sceIoWrite\n"
    "__zeropsp_rt_sceIoWrite:\n"
    "    jr $ra\n"
    "    nop\n"
    "    .section .rodata.sceNid.zeropsp_rt.sceIoWrite,\"a\",@progbits\n"
    "    .p2align 2\n"
    "__zeropsp_rt_nid_sceIoWrite:\n"
    "    .word 0x42EC03AC\n"
    "    .section .lib.stub.zeropsp_rt.sceIoWrite,\"a\",@progbits\n"
    "    .p2align 2\n"
    "__zeropsp_rt_stub_sceIoWrite:\n"
    "    .word __zeropsp_rt_lib_IoFileMgrForUser\n"
    "    .hword 0x0000\n"
    "    .hword 0x4001\n"
    "    .byte 5\n"
    "    .byte 0\n"
    "    .hword 1\n"
    "    .word __zeropsp_rt_nid_sceIoWrite\n"
    "    .word __zeropsp_rt_sceIoWrite\n"
    "    .set pop\n"
    "    .text\n");

extern int __zeropsp_rt_sceKernelStderr(void);
extern int __zeropsp_rt_sceIoWrite(int fd, const void *data, int size);

/* PSP user memory, including the extended partition of 64 MiB models; every managed object lives inside it. */
#define ZEROPSP_USER_MEMORY_START 0x08000000u
#define ZEROPSP_USER_MEMORY_END 0x0C000000u
#define ZEROPSP_MAX_REPORTED_CHARS 0x10000
#define ZEROPSP_REPORT_CAPACITY 384u

static uint32_t zeropsp_append(char *buffer, uint32_t position, const char *text)
{
    while (*text != '\0' && position < ZEROPSP_REPORT_CAPACITY - 1u)
    {
        buffer[position++] = *text++;
    }

    return position;
}

static int zeropsp_is_user_range(const void *ptr, uint32_t size)
{
    uintptr_t address = (uintptr_t)ptr;

    return (address & 3u) == 0u
        && address >= ZEROPSP_USER_MEMORY_START
        && size <= ZEROPSP_USER_MEMORY_END - ZEROPSP_USER_MEMORY_START
        && address <= ZEROPSP_USER_MEMORY_END - size;
}

/*
 * Writes "ZeroPsp fatal error: <exception message> [<reason>]" (or "ZeroPsp fatal error: <reason>" without an
 * exception) to the PSP stderr descriptor, which PPSSPP records in its log and PSPLink forwards to the host.
 * The message is read without running managed code: ZeroPsp.CoreLib lays out System.Exception as
 * [MethodTable*][string _message] and System.String as [MethodTable*][int32 length][UTF-16 chars].
 * Every pointer is range-checked first, and characters outside printable ASCII are written as '?'.
 */
static void zeropsp_report_fatal(const char *reason, const void *ex)
{
    char buffer[ZEROPSP_REPORT_CAPACITY];
    uint32_t position = zeropsp_append(buffer, 0u, "ZeroPsp fatal error: ");

    if (ex == (const void *)0)
    {
        position = zeropsp_append(buffer, position, reason);
    }
    else
    {
        const uint32_t *message = zeropsp_is_user_range(ex, 8u)
            ? (const uint32_t *)(uintptr_t)((const uint32_t *)ex)[1]
            : (const uint32_t *)0;

        if (message != (const uint32_t *)0 && zeropsp_is_user_range(message, 8u))
        {
            int32_t length = (int32_t)message[1];
            const uint16_t *chars = (const uint16_t *)(message + 2);

            if (length >= 0 && length <= ZEROPSP_MAX_REPORTED_CHARS && zeropsp_is_user_range(chars, (uint32_t)length * 2u))
            {
                for (int32_t i = 0; i < length && position < ZEROPSP_REPORT_CAPACITY - 1u; i++)
                {
                    uint16_t c = chars[i];
                    buffer[position++] = (c >= 0x20u && c < 0x7Fu) ? (char)c : '?';
                }
            }
            else
            {
                position = zeropsp_append(buffer, position, "(unreadable message)");
            }
        }
        else
        {
            position = zeropsp_append(buffer, position, "(no message)");
        }

        position = zeropsp_append(buffer, position, " [");
        position = zeropsp_append(buffer, position, reason);
        position = zeropsp_append(buffer, position, "]");
    }

    buffer[position++] = '\n';

    int fd = __zeropsp_rt_sceKernelStderr();

    if (fd >= 0)
    {
        (void)__zeropsp_rt_sceIoWrite(fd, buffer, (int)position);
    }
}

__attribute__((noreturn)) static void zeropsp_fatal_exit(const char *reason, const void *ex)
{
    zeropsp_report_fatal(reason, ex);
    sceKernelExitGame();
    for (;;)
    {
    }
}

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
    zeropsp_fatal_exit("more than 8 concurrent unmanaged-to-managed entries (shadow-stack slots exhausted); the application exits", (const void *)0);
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

/*
 * Exception handling is not implemented: catch and finally blocks never run, so every managed throw is reported on
 * stderr and terminates the application immediately.
 */
void RhpHandleUnhandledException(void *shadow_stack, void *ex)
{
    (void)shadow_stack;
    zeropsp_fatal_exit("unhandled managed exception; the application exits", ex);
}

void RhpThrowEx(void *shadow_stack, void *ex)
{
    (void)shadow_stack;
    zeropsp_fatal_exit("managed exception thrown; exception handling is not supported, so the application exits", ex);
}

void RhpRethrow(void *shadow_stack, void *ex)
{
    (void)shadow_stack;
    zeropsp_fatal_exit("managed exception rethrown; exception handling is not supported, so the application exits", ex);
}

void RhpFallbackFailFast(void)
{
    zeropsp_fatal_exit("managed fail-fast requested; the application exits", (const void *)0);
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
