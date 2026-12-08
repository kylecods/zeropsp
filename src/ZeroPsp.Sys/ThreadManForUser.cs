namespace ZeroPsp.Sys
{
    /// <summary>
    /// Clean-room NID bindings for the PSP <c>ThreadManForUser</c> kernel thread, callback, and semaphore library.
    /// </summary>
    /// <remarks>
    /// Provides thread creation, lifecycle control, kernel callbacks, semaphores, and microsecond delays.
    /// </remarks>
    [PspLibrary("ThreadManForUser", Flags = 0x4001)]
    public static unsafe partial class ThreadManForUser
    {
        #region Public Methods

        /// <summary>
        /// Creates a kernel callback object bound to a callback handler function.
        /// </summary>
        /// <param name="name">Null-terminated ASCII callback name.</param>
        /// <param name="func">Native callback function pointer.</param>
        /// <param name="arg">Optional user argument pointer.</param>
        /// <returns>
        /// A positive callback UID on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0xE81CAF8F</c>.
        /// </remarks>
        [PspImport(Nid = 0xE81CAF8Fu)]
        public static partial int sceKernelCreateCallback(byte* name, void* func, void* arg);

        /// <summary>
        /// Creates a counting semaphore.
        /// </summary>
        /// <param name="name">Null-terminated ASCII semaphore name.</param>
        /// <param name="attr">Semaphore attribute flags.</param>
        /// <param name="initVal">Initial semaphore count.</param>
        /// <param name="maxVal">Maximum semaphore count.</param>
        /// <param name="option">Optional semaphore creation parameter pointer.</param>
        /// <returns>
        /// A positive semaphore UID on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0xD6DA4BA1</c>.
        /// </remarks>
        [PspImport(Nid = 0xD6DA4BA1u)]
        public static partial int sceKernelCreateSema(byte* name, uint attr, int initVal, int maxVal, void* option);

        /// <summary>
        /// Creates a new user-mode thread.
        /// </summary>
        /// <param name="name">Null-terminated ASCII thread name.</param>
        /// <param name="entry">Thread entry point function pointer.</param>
        /// <param name="initPriority">Initial scheduling priority (<c>16</c>–<c>111</c> for user threads).</param>
        /// <param name="stackSize">Thread stack size in bytes.</param>
        /// <param name="attr">Thread attribute flags (for example, <c>PSP_THREAD_ATTR_USER = 0x80000000</c>).</param>
        /// <param name="option">Optional <c>SceKernelThreadOptParam*</c> pointer.</param>
        /// <returns>
        /// A positive thread UID on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0x446D8DE6</c>.
        /// </remarks>
        [PspImport(Nid = 0x446D8DE6u)]
        public static partial int sceKernelCreateThread(byte* name, void* entry, int initPriority, int stackSize, uint attr, void* option);

        /// <summary>
        /// Delays execution of the calling thread by the specified number of microseconds.
        /// </summary>
        /// <param name="microseconds">Delay duration in microseconds.</param>
        /// <returns>
        /// <c>0</c> on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0xCEADEB47</c>.
        /// </remarks>
        [PspImport(Nid = 0xCEADEB47u)]
        public static partial int sceKernelDelayThread(uint microseconds);

        /// <summary>
        /// Delays execution of the calling thread while dispatching pending kernel callbacks.
        /// </summary>
        /// <param name="microseconds">Delay duration in microseconds.</param>
        /// <returns>
        /// <c>0</c> on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0x68DA9E36</c>.
        /// </remarks>
        [PspImport(Nid = 0x68DA9E36u)]
        public static partial int sceKernelDelayThreadCB(uint microseconds);

        /// <summary>
        /// Deletes a semaphore created by <see cref="sceKernelCreateSema"/>.
        /// </summary>
        /// <param name="semaId">Semaphore UID.</param>
        /// <returns>
        /// <c>0</c> on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0x28B6489C</c>.
        /// </remarks>
        [PspImport(Nid = 0x28B6489Cu)]
        public static partial int sceKernelDeleteSema(int semaId);

        /// <summary>
        /// Deletes a stopped or exited thread.
        /// </summary>
        /// <param name="threadId">Thread UID.</param>
        /// <returns>
        /// <c>0</c> on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0x9FA03CD3</c>.
        /// </remarks>
        [PspImport(Nid = 0x9FA03CD3u)]
        public static partial int sceKernelDeleteThread(int threadId);

        /// <summary>
        /// Exits and immediately deletes the calling thread.
        /// </summary>
        /// <param name="status">Thread exit status code.</param>
        /// <returns>
        /// Does not return on success; otherwise a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0x809CE29B</c>.
        /// </remarks>
        [PspImport(Nid = 0x809CE29Bu)]
        public static partial int sceKernelExitDeleteThread(int status);

        /// <summary>
        /// Terminates execution of the calling thread without deleting its descriptor.
        /// </summary>
        /// <param name="status">Thread exit status code.</param>
        /// <returns>
        /// Does not return on success; otherwise a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0xAA73C935</c>.
        /// </remarks>
        [PspImport(Nid = 0xAA73C935u)]
        public static partial int sceKernelExitThread(int status);

        /// <summary>
        /// Returns the thread UID of the currently executing thread.
        /// </summary>
        /// <returns>
        /// The calling thread UID on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0x293B45B8</c>.
        /// </remarks>
        [PspImport(Nid = 0x293B45B8u)]
        public static partial int sceKernelGetThreadId();

        /// <summary>
        /// Signals a semaphore, incrementing its count by <paramref name="signal"/>.
        /// </summary>
        /// <param name="semaId">Semaphore UID.</param>
        /// <param name="signal">Increment count.</param>
        /// <returns>
        /// <c>0</c> on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0x3F53E640</c>.
        /// </remarks>
        [PspImport(Nid = 0x3F53E640u)]
        public static partial int sceKernelSignalSema(int semaId, int signal);

        /// <summary>
        /// Suspends the calling thread until woken by another thread.
        /// </summary>
        /// <returns>
        /// <c>0</c> on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0x9ACE131E</c>.
        /// </remarks>
        [PspImport(Nid = 0x9ACE131Eu)]
        public static partial int sceKernelSleepThread();

        /// <summary>
        /// Suspends the calling thread while allowing kernel callbacks (such as the Home button exit callback) to run.
        /// </summary>
        /// <returns>
        /// <c>0</c> on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0x82826F70</c>.
        /// </remarks>
        [PspImport(Nid = 0x82826F70u)]
        public static partial int sceKernelSleepThreadCB();

        /// <summary>
        /// Starts execution of a created thread.
        /// </summary>
        /// <param name="threadId">Thread UID returned by <see cref="sceKernelCreateThread"/>.</param>
        /// <param name="argLen">Length in bytes of <paramref name="argp"/>.</param>
        /// <param name="argp">Optional argument buffer copied to the thread stack.</param>
        /// <returns>
        /// <c>0</c> on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0xF475845D</c>.
        /// </remarks>
        [PspImport(Nid = 0xF475845Du)]
        public static partial int sceKernelStartThread(int threadId, uint argLen, void* argp);

        /// <summary>
        /// Waits until a semaphore count reaches <paramref name="signal"/> and consumes it.
        /// </summary>
        /// <param name="semaId">Semaphore UID.</param>
        /// <param name="signal">Decrement count to acquire.</param>
        /// <param name="timeout">Optional pointer to timeout in microseconds, or <see langword="null"/> to wait indefinitely.</param>
        /// <returns>
        /// <c>0</c> on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0x4E3A1105</c>.
        /// </remarks>
        [PspImport(Nid = 0x4E3A1105u)]
        public static partial int sceKernelWaitSema(int semaId, int signal, uint* timeout);

        /// <summary>
        /// Waits until the specified thread finishes execution or an optional timeout expires.
        /// </summary>
        /// <param name="threadId">Thread UID returned by <see cref="sceKernelCreateThread"/>.</param>
        /// <param name="timeout">Optional pointer to timeout in microseconds, or <see langword="null"/> to wait indefinitely.</param>
        /// <returns>
        /// <c>0</c> on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0x278C0DF5</c>.
        /// </remarks>
        [PspImport(Nid = 0x278C0DF5u)]
        public static partial int sceKernelWaitThreadEnd(int threadId, uint* timeout);

        #endregion
    }
}
