using System.Runtime.InteropServices;

namespace ZeroPsp.Sys
{
    /// <summary>
    /// Native 16-byte PSP calendar date and time structure used by <c>sceRtc</c> and <c>SceIoStat</c>.
    /// </summary>
    /// <remarks>
    /// Matches the exact 16-byte <c>ScePspDateTime</c> layout.
    /// </remarks>
    [StructLayout(LayoutKind.Sequential)]
    public struct ScePspDateTime
    {
        #region Fields

        /// <summary>
        /// Calendar year.
        /// </summary>
        public ushort Year;

        /// <summary>
        /// Calendar month (<c>1</c>–<c>12</c>).
        /// </summary>
        public ushort Month;

        /// <summary>
        /// Day of month (<c>1</c>–<c>31</c>).
        /// </summary>
        public ushort Day;

        /// <summary>
        /// Hour (<c>0</c>–<c>23</c>).
        /// </summary>
        public ushort Hour;

        /// <summary>
        /// Minute (<c>0</c>–<c>59</c>).
        /// </summary>
        public ushort Minute;

        /// <summary>
        /// Second (<c>0</c>–<c>59</c>).
        /// </summary>
        public ushort Second;

        /// <summary>
        /// Microseconds (<c>0</c>–<c>999999</c>).
        /// </summary>
        public uint Microsecond;

        #endregion
    }
}
