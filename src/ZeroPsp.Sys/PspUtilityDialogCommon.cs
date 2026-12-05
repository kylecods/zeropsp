using System.Runtime.InteropServices;

namespace ZeroPsp.Sys
{
    /// <summary>
    /// Common 48-byte header shared by PSP <c>sceUtility</c> dialog parameter structures.
    /// </summary>
    /// <remarks>
    /// Matches the native <c>pspUtilityDialogCommon</c> structure layout.
    /// </remarks>
    [StructLayout(LayoutKind.Sequential)]
    public unsafe struct PspUtilityDialogCommon
    {
        #region Fields

        /// <summary>
        /// Total size of the enclosing dialog parameter struct in bytes.
        /// </summary>
        public uint Size;

        /// <summary>
        /// System language identifier.
        /// </summary>
        public int Language;

        /// <summary>
        /// Confirm/cancel button swap assignment (<c>0</c> = Circle confirm, <c>1</c> = Cross confirm).
        /// </summary>
        public int ButtonSwap;

        /// <summary>
        /// Priority of the dialog graphics thread.
        /// </summary>
        public int GraphicsThread;

        /// <summary>
        /// Priority of the dialog file access thread.
        /// </summary>
        public int AccessThread;

        /// <summary>
        /// Priority of the dialog font thread.
        /// </summary>
        public int FontThread;

        /// <summary>
        /// Priority of the dialog sound thread.
        /// </summary>
        public int SoundThread;

        /// <summary>
        /// Dialog completion result code.
        /// </summary>
        public int Result;

        /// <summary>
        /// Reserved words initialized to zero.
        /// </summary>
        public fixed int Reserved[4];

        #endregion
    }
}
