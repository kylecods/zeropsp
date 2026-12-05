using System;

namespace ZeroPsp.Sys
{
    /// <summary>
    /// File open mode flags for <c>IoFileMgrForUser.sceIoOpen</c>.
    /// </summary>
    /// <remarks>
    /// Flags correspond to the PSP <c>PSP_O_*</c> file descriptor constants.
    /// </remarks>
    [Flags]
    public enum PspIoOpenFlags : int
    {
        /// <summary>
        /// Open for reading only (<c>PSP_O_RDONLY</c>).
        /// </summary>
        ReadOnly = 0x0001,

        /// <summary>
        /// Open for writing only (<c>PSP_O_WRONLY</c>).
        /// </summary>
        WriteOnly = 0x0002,

        /// <summary>
        /// Open for both reading and writing (<c>PSP_O_RDWR</c>).
        /// </summary>
        ReadWrite = ReadOnly | WriteOnly,

        /// <summary>
        /// Non-blocking I/O (<c>PSP_O_NBLOCK</c>).
        /// </summary>
        NonBlock = 0x0004,

        /// <summary>
        /// Open directory entry (<c>PSP_O_DIROPEN</c>).
        /// </summary>
        Directory = 0x0008,

        /// <summary>
        /// Append writes to end of file (<c>PSP_O_APPEND</c>).
        /// </summary>
        Append = 0x0100,

        /// <summary>
        /// Create file if it does not exist (<c>PSP_O_CREAT</c>).
        /// </summary>
        Create = 0x0200,

        /// <summary>
        /// Truncate existing file to zero length (<c>PSP_O_TRUNC</c>).
        /// </summary>
        Truncate = 0x0400,

        /// <summary>
        /// Fail if file already exists when creating (<c>PSP_O_EXCL</c>).
        /// </summary>
        Exclusive = 0x0800,

        /// <summary>
        /// Asynchronous no-wait mode (<c>PSP_O_NOWAIT</c>).
        /// </summary>
        NoWait = 0x8000
    }
}
