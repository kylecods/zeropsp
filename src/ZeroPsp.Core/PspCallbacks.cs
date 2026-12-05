using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;

using ZeroPsp.Sys;

namespace ZeroPsp.Core
{
    /// <summary>
    /// Manages PSP Home-button exit callback registration so homebrew applications exit cleanly from the PSP XMB pause menu.
    /// </summary>
    /// <remarks>
    /// Uses <see cref="UnmanagedCallersOnlyAttribute"/> callbacks without reflection or managed delegate marshaling.
    /// </remarks>
    public static class PspCallbacks
    {
        #region Fields

        private static int s_isRunning = 1;

        #endregion

        #region Properties

        /// <summary>
        /// Gets a value indicating whether the application should continue running (becomes <see langword="false"/> when the PSP requests exit).
        /// </summary>
        public static bool IsRunning => Volatile.Read(ref s_isRunning) != 0;

        #endregion

        #region Public Methods

        /// <summary>
        /// Marks <see cref="IsRunning"/> as <see langword="false"/> so the main loop can terminate cleanly.
        /// </summary>
        /// <remarks>
        /// Automatically invoked by the registered kernel exit callback when the user confirms exit via the Home menu.
        /// </remarks>
        public static void RequestExit()
        {
            Volatile.Write(ref s_isRunning, 0);
        }

        /// <summary>
        /// Resets <see cref="IsRunning"/> to <see langword="true"/>, spawns the callback thread, and registers the PSP exit callback.
        /// </summary>
        /// <returns>
        /// <c>0</c> on success, or a negative PSP kernel error code.
        /// </returns>
        /// <remarks>
        /// Call once at startup before entering the application's main loop.
        /// </remarks>
        public static int SetupExitCallbacks()
        {
            Volatile.Write(ref s_isRunning, 1);

            unsafe
            {
                byte* threadName = stackalloc byte[20];
                CopyAscii("ZeroPspExitThread", threadName, 20);

                delegate* unmanaged[Cdecl]<uint, void*, int> threadEntry = &CallbackThreadEntry;
                int threadId = ThreadManForUser.sceKernelCreateThread(
                    threadName,
                    threadEntry,
                    0x11,
                    0x0FA0,
                    0u,
                    null);

                if (threadId < 0)
                {
                    return threadId;
                }

                int startResult = ThreadManForUser.sceKernelStartThread(threadId, 0u, null);

                if (startResult < 0)
                {
                    _ = ThreadManForUser.sceKernelDeleteThread(threadId);

                    return startResult;
                }

                return 0;
            }
        }

        #endregion

        #region Private Methods

        [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
        private static unsafe int CallbackThreadEntry(uint args, void* argp)
        {
            byte* cbName = stackalloc byte[16];
            CopyAscii("ZeroPspExitCb", cbName, 16);

            delegate* unmanaged[Cdecl]<int, int, void*, int> exitHandler = &ExitCallbackHandler;
            int callbackId = ThreadManForUser.sceKernelCreateCallback(cbName, exitHandler, null);

            if (callbackId >= 0)
            {
                _ = LoadExecForUser.sceKernelRegisterExitCallback(callbackId);
            }

            _ = ThreadManForUser.sceKernelSleepThreadCB();

            return 0;
        }

        private static unsafe void CopyAscii(string source, byte* destination, int capacity)
        {
            int count = source.Length < (capacity - 1) ? source.Length : (capacity - 1);

            for (int i = 0; i < count; i++)
            {
                destination[i] = (byte)source[i];
            }

            destination[count] = 0;
        }

        [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
        private static unsafe int ExitCallbackHandler(int arg1, int arg2, void* common)
        {
            Volatile.Write(ref s_isRunning, 0);

            return 0;
        }

        #endregion
    }
}
