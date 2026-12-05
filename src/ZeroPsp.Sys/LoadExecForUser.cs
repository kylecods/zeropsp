namespace ZeroPsp.Sys
{
    /// <summary>
    /// Clean-room NID bindings for the PSP <c>LoadExecForUser</c> kernel library.
    /// </summary>
    /// <remarks>
    /// Provides application termination and Home-button exit callback registration syscalls.
    /// </remarks>
    [PspLibrary("LoadExecForUser", Flags = 0x4001)]
    public static partial class LoadExecForUser
    {
        #region Public Methods

        /// <summary>
        /// Terminates the running homebrew application and returns to the PSP XMB.
        /// </summary>
        /// <remarks>
        /// NID <c>0x05572A5F</c>.
        /// </remarks>
        [PspImport(Nid = 0x05572A5Fu)]
        public static partial void sceKernelExitGame();

        /// <summary>
        /// Registers a kernel exit callback created via <c>ThreadManForUser.sceKernelCreateCallback</c>.
        /// </summary>
        /// <param name="callbackId">Callback UID returned by <c>sceKernelCreateCallback</c>.</param>
        /// <returns>
        /// <c>0</c> on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0x4AC57943</c>.
        /// </remarks>
        [PspImport(Nid = 0x4AC57943u)]
        public static partial int sceKernelRegisterExitCallback(int callbackId);

        #endregion
    }
}
