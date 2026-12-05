namespace ZeroPsp.Sys
{
    /// <summary>
    /// Clean-room NID bindings for the PSP <c>IoFileMgrForUser</c> filesystem I/O library.
    /// </summary>
    /// <remarks>
    /// Provides file, directory, and seek operations for Memory Stick (<c>ms0:/</c>) and UMD (<c>disc0:/</c>) devices.
    /// </remarks>
    [PspLibrary("IoFileMgrForUser", Flags = 0x4001)]
    public static unsafe partial class IoFileMgrForUser
    {
        #region Public Methods

        /// <summary>
        /// Closes an open file descriptor.
        /// </summary>
        /// <param name="fd">File descriptor returned by <see cref="sceIoOpen"/>.</param>
        /// <returns>
        /// <c>0</c> on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0x810C4BC3</c>.
        /// </remarks>
        [PspImport(Nid = 0x810C4BC3u)]
        public static partial int sceIoClose(int fd);

        /// <summary>
        /// Retrieves file metadata into a <see cref="SceIoStat"/> structure.
        /// </summary>
        /// <param name="file">Null-terminated ASCII file path.</param>
        /// <param name="stat">Pointer to destination <see cref="SceIoStat"/> structure.</param>
        /// <returns>
        /// <c>0</c> on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0xACE946E8</c>.
        /// </remarks>
        [PspImport(Nid = 0xACE946E8u)]
        public static partial int sceIoGetstat(byte* file, SceIoStat* stat);

        /// <summary>
        /// Repositions the 64-bit file offset of an open file descriptor.
        /// </summary>
        /// <param name="fd">File descriptor returned by <see cref="sceIoOpen"/>.</param>
        /// <param name="offset">Signed 64-bit byte offset.</param>
        /// <param name="whence">Seek origin encoded as <see cref="PspIoWhence"/>.</param>
        /// <returns>
        /// The resulting 64-bit file offset on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0x27EB27B8</c>.
        /// </remarks>
        [PspImport(Nid = 0x27EB27B8u)]
        public static partial long sceIoLseek(int fd, long offset, int whence);

        /// <summary>
        /// Repositions the 32-bit file offset of an open file descriptor.
        /// </summary>
        /// <param name="fd">File descriptor returned by <see cref="sceIoOpen"/>.</param>
        /// <param name="offset">Signed 32-bit byte offset.</param>
        /// <param name="whence">Seek origin encoded as <see cref="PspIoWhence"/>.</param>
        /// <returns>
        /// The resulting 32-bit file offset on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0x68963324</c>.
        /// </remarks>
        [PspImport(Nid = 0x68963324u)]
        public static partial int sceIoLseek32(int fd, int offset, int whence);

        /// <summary>
        /// Creates a directory at the specified path.
        /// </summary>
        /// <param name="dir">Null-terminated ASCII directory path.</param>
        /// <param name="mode">POSIX-style directory permission mask (typically <c>0777</c> octal = <c>0x1FF</c>).</param>
        /// <returns>
        /// <c>0</c> on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0x06A70004</c>.
        /// </remarks>
        [PspImport(Nid = 0x06A70004u)]
        public static partial int sceIoMkdir(byte* dir, int mode);

        /// <summary>
        /// Opens or creates a file and returns its descriptor.
        /// </summary>
        /// <param name="file">Null-terminated ASCII file path (for example, <c>"ms0:/data.bin"</c>).</param>
        /// <param name="flags">Open flags (<see cref="PspIoOpenFlags"/>).</param>
        /// <param name="mode">File permissions used when creating a file (typically <c>0x1FF</c>).</param>
        /// <returns>
        /// A non-negative file descriptor on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0x109F50BC</c>.
        /// </remarks>
        [PspImport(Nid = 0x109F50BCu)]
        public static partial int sceIoOpen(byte* file, int flags, int mode);

        /// <summary>
        /// Reads bytes from an open file descriptor into a buffer.
        /// </summary>
        /// <param name="fd">File descriptor returned by <see cref="sceIoOpen"/>.</param>
        /// <param name="data">Destination buffer pointer.</param>
        /// <param name="size">Maximum number of bytes to read.</param>
        /// <returns>
        /// The number of bytes actually read on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0x6A638D83</c>.
        /// </remarks>
        [PspImport(Nid = 0x6A638D83u)]
        public static partial int sceIoRead(int fd, void* data, int size);

        /// <summary>
        /// Deletes the specified file.
        /// </summary>
        /// <param name="file">Null-terminated ASCII file path.</param>
        /// <returns>
        /// <c>0</c> on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0xF27A9C51</c>.
        /// </remarks>
        [PspImport(Nid = 0xF27A9C51u)]
        public static partial int sceIoRemove(byte* file);

        /// <summary>
        /// Writes bytes from a buffer to an open file descriptor.
        /// </summary>
        /// <param name="fd">File descriptor returned by <see cref="sceIoOpen"/>.</param>
        /// <param name="data">Source buffer pointer.</param>
        /// <param name="size">Number of bytes to write.</param>
        /// <returns>
        /// The number of bytes written on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0x42EC03AC</c>.
        /// </remarks>
        [PspImport(Nid = 0x42EC03ACu)]
        public static partial int sceIoWrite(int fd, void* data, int size);

        #endregion
    }
}
