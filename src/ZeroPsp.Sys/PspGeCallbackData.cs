using System.Runtime.InteropServices;

namespace ZeroPsp.Sys
{
    /// <summary>
    /// Callback registration structure passed to <c>SceGeUser.sceGeSetCallback</c>.
    /// </summary>
    /// <remarks>
    /// Matches the native PSP <c>PspGeCallbackData</c> structure (four pointer-sized fields).
    /// </remarks>
    [StructLayout(LayoutKind.Sequential)]
    public unsafe struct PspGeCallbackData
    {
        #region Fields

        /// <summary>
        /// GE signal callback function pointer.
        /// </summary>
        public void* SignalFunc;

        /// <summary>
        /// User context pointer passed to <see cref="SignalFunc"/>.
        /// </summary>
        public void* SignalArg;

        /// <summary>
        /// GE finish callback function pointer.
        /// </summary>
        public void* FinishFunc;

        /// <summary>
        /// User context pointer passed to <see cref="FinishFunc"/>.
        /// </summary>
        public void* FinishArg;

        #endregion
    }
}
