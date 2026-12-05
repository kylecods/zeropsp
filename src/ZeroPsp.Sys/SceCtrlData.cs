using System.Runtime.InteropServices;

namespace ZeroPsp.Sys
{
    /// <summary>
    /// Native 16-byte controller sample structure filled by <c>sceCtrlReadBufferPositive</c> and <c>sceCtrlPeekBufferPositive</c>.
    /// </summary>
    /// <remarks>
    /// Matches the exact 16-byte PSP <c>SceCtrlData</c> C ABI layout.
    /// </remarks>
    [StructLayout(LayoutKind.Sequential)]
    public unsafe struct SceCtrlData
    {
        #region Fields

        /// <summary>
        /// Kernel microsecond sample timestamp.
        /// </summary>
        public uint TimeStamp;

        /// <summary>
        /// Pressed button bitmask (<see cref="PspCtrlButtons"/>).
        /// </summary>
        public PspCtrlButtons Buttons;

        /// <summary>
        /// Analog stick horizontal axis (<c>0</c>–<c>255</c>, center ~<c>128</c>).
        /// </summary>
        public byte Lx;

        /// <summary>
        /// Analog stick vertical axis (<c>0</c>–<c>255</c>, center ~<c>128</c>).
        /// </summary>
        public byte Ly;

        /// <summary>
        /// Reserved padding bytes.
        /// </summary>
        public fixed byte Reserved[6];

        #endregion
    }
}
