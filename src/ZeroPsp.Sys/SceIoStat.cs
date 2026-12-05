using System.Runtime.InteropServices;

namespace ZeroPsp.Sys
{
    /// <summary>
    /// Native 88-byte PSP file status structure populated by <c>IoFileMgrForUser.sceIoGetstat</c>.
    /// </summary>
    /// <remarks>
    /// Matches the exact 88-byte PSP <c>SceIoStat</c> ABI layout.
    /// </remarks>
    [StructLayout(LayoutKind.Sequential)]
    public unsafe struct SceIoStat
    {
        #region Fields

        /// <summary>
        /// File mode permission bits.
        /// </summary>
        public int Mode;

        /// <summary>
        /// File attribute flags.
        /// </summary>
        public uint Attributes;

        /// <summary>
        /// File size in bytes.
        /// </summary>
        public long Size;

        /// <summary>
        /// Creation timestamp.
        /// </summary>
        public ScePspDateTime CreationTime;

        /// <summary>
        /// Last access timestamp.
        /// </summary>
        public ScePspDateTime AccessTime;

        /// <summary>
        /// Last modification timestamp.
        /// </summary>
        public ScePspDateTime ModificationTime;

        /// <summary>
        /// Driver-specific private words.
        /// </summary>
        public fixed uint Private[6];

        #endregion
    }
}
