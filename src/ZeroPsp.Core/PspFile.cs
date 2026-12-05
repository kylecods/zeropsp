using System;
using System.IO;
using System.Text;

using ZeroPsp.Sys;
using ZeroPsp.Sys.Memory;

namespace ZeroPsp.Core
{
    /// <summary>
    /// Safe arena-backed file I/O wrapper around PSP <c>IoFileMgrForUser</c> syscalls.
    /// </summary>
    /// <remarks>
    /// Validates paths and bounds fail-first and marshals UTF-8 null-terminated paths via stack memory without reflection.
    /// </remarks>
    public static class PspFile
    {
        #region Fields

        private const int DefaultMode = 0x1FF;
        private const int MaxStackPathBytes = 256;

        #endregion

        #region Public Methods

        /// <summary>
        /// Opens and reads an entire file from PSP storage into memory allocated from <paramref name="arena"/>.
        /// </summary>
        /// <param name="path">PSP file path (for example, <c>"ms0:/PSP/GAME/APP/data.bin"</c>).</param>
        /// <param name="arena">Arena allocator providing backing storage for the file contents.</param>
        /// <returns>
        /// A <see cref="ReadOnlySpan{T}"/> over the arena-allocated file bytes.
        /// </returns>
        /// <remarks>
        /// Validates the path and arena upfront, opens with <see cref="PspIoOpenFlags.ReadOnly"/>, queries size via <c>sceIoLseek</c>, and closes the descriptor deterministically.
        /// </remarks>
        public static ReadOnlySpan<byte> ReadAllBytes(string path, PspArena arena)
        {
            ValidatePath(path);
            ArgumentNullException.ThrowIfNull(arena);

            int maxBytes = Encoding.UTF8.GetByteCount(path) + 1;

            if (maxBytes > MaxStackPathBytes)
            {
                throw new ArgumentException($"File path UTF-8 byte length ({maxBytes - 1}) exceeds maximum supported {MaxStackPathBytes - 1} bytes.", nameof(path));
            }

            unsafe
            {
                byte* pathPtr = stackalloc byte[MaxStackPathBytes];
                EncodeNullTerminatedPath(path, pathPtr, MaxStackPathBytes);

                int fd = IoFileMgrForUser.sceIoOpen(pathPtr, (int)PspIoOpenFlags.ReadOnly, DefaultMode);

                if (fd < 0)
                {
                    throw new IOException($"sceIoOpen failed for '{path}' with PSP error 0x{fd:X8}.");
                }

                try
                {
                    long size = IoFileMgrForUser.sceIoLseek(fd, 0L, (int)PspIoWhence.End);

                    if (size < 0L)
                    {
                        throw new IOException($"sceIoLseek(End) failed for '{path}' with PSP error 0x{size:X8}.");
                    }

                    if (size > int.MaxValue)
                    {
                        throw new IOException($"File '{path}' size ({size} bytes) exceeds 32-bit span capacity.");
                    }

                    long rewind = IoFileMgrForUser.sceIoLseek(fd, 0L, (int)PspIoWhence.Set);

                    if (rewind < 0L)
                    {
                        throw new IOException($"sceIoLseek(Set) failed for '{path}' with PSP error 0x{rewind:X8}.");
                    }

                    int intSize = (int)size;

                    if (intSize == 0)
                    {
                        return ReadOnlySpan<byte>.Empty;
                    }

                    byte* dest = (byte*)arena.Allocate((nuint)intSize, alignment: 16);
                    int totalRead = 0;

                    while (totalRead < intSize)
                    {
                        int read = IoFileMgrForUser.sceIoRead(fd, dest + totalRead, intSize - totalRead);

                        if (read < 0)
                        {
                            throw new IOException($"sceIoRead failed for '{path}' with PSP error 0x{read:X8}.");
                        }

                        if (read == 0)
                        {
                            break;
                        }

                        totalRead += read;
                    }

                    return new ReadOnlySpan<byte>(dest, totalRead);
                }
                finally
                {
                    _ = IoFileMgrForUser.sceIoClose(fd);
                }
            }
        }

        /// <summary>
        /// Writes <paramref name="data"/> to <paramref name="path"/>, creating or truncating the file.
        /// </summary>
        /// <param name="path">Destination PSP file path.</param>
        /// <param name="data">Bytes to write.</param>
        /// <remarks>
        /// Validates the path fail-first and opens with <c>WriteOnly | Create | Truncate</c>.
        /// </remarks>
        public static void WriteAllBytes(string path, ReadOnlySpan<byte> data)
        {
            ValidatePath(path);

            int maxBytes = Encoding.UTF8.GetByteCount(path) + 1;

            if (maxBytes > MaxStackPathBytes)
            {
                throw new ArgumentException($"File path UTF-8 byte length ({maxBytes - 1}) exceeds maximum supported {MaxStackPathBytes - 1} bytes.", nameof(path));
            }

            unsafe
            {
                byte* pathPtr = stackalloc byte[MaxStackPathBytes];
                EncodeNullTerminatedPath(path, pathPtr, MaxStackPathBytes);

                int flags = (int)(PspIoOpenFlags.WriteOnly | PspIoOpenFlags.Create | PspIoOpenFlags.Truncate);
                int fd = IoFileMgrForUser.sceIoOpen(pathPtr, flags, DefaultMode);

                if (fd < 0)
                {
                    throw new IOException($"sceIoOpen for write failed for '{path}' with PSP error 0x{fd:X8}.");
                }

                try
                {
                    fixed (byte* srcPtr = data)
                    {
                        int totalWritten = 0;

                        while (totalWritten < data.Length)
                        {
                            int written = IoFileMgrForUser.sceIoWrite(fd, srcPtr + totalWritten, data.Length - totalWritten);

                            if (written < 0)
                            {
                                throw new IOException($"sceIoWrite failed for '{path}' with PSP error 0x{written:X8}.");
                            }

                            if (written == 0)
                            {
                                throw new IOException($"sceIoWrite wrote 0 bytes before completing '{path}'.");
                            }

                            totalWritten += written;
                        }
                    }
                }
                finally
                {
                    _ = IoFileMgrForUser.sceIoClose(fd);
                }
            }
        }

        #endregion

        #region Private Methods

        private static unsafe void EncodeNullTerminatedPath(string path, byte* destination, int capacity)
        {
            int written = Encoding.UTF8.GetBytes(path.AsSpan(), new Span<byte>(destination, capacity - 1));
            destination[written] = 0;
        }

        private static void ValidatePath(string path)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(path);

            if (path.Contains('\0', StringComparison.Ordinal))
            {
                throw new ArgumentException("PSP file path cannot contain embedded null characters.", nameof(path));
            }
        }

        #endregion
    }
}
