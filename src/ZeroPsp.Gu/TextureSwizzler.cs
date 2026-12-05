using System;

namespace ZeroPsp.Gu
{
    /// <summary>
    /// Converts linear texture pixel data into the PlayStation Portable GE's 16x8-byte swizzled memory layout and back.
    /// </summary>
    /// <remarks>
    /// Swizzling groups texels into 16-byte by 8-row cache tiles (128 bytes per tile) to improve GE texture cache locality.
    /// </remarks>
    public static class TextureSwizzler
    {
        #region Fields

        private const int TileByteWidth = 16;
        private const int TileHeight = 8;

        #endregion

        #region Public Methods

        /// <summary>
        /// Swizzles linear texture rows into PSP 16x8-byte tiled layout.
        /// </summary>
        /// <param name="source">Linear source pixel buffer.</param>
        /// <param name="destination">Swizzled destination buffer.</param>
        /// <param name="byteWidth">Row stride in bytes (must be a positive multiple of <c>16</c>).</param>
        /// <param name="height">Image height in rows (must be a positive multiple of <c>8</c>).</param>
        /// <example>
        /// <code>
        /// TextureSwizzler.Swizzle(linearRgba, swizzledRgba, byteWidth: 64 * 4, height: 64);
        /// </code>
        /// </example>
        /// <remarks>
        /// Validates dimensions and buffer capacities fail-first before copying any tiles.
        /// </remarks>
        public static void Swizzle(ReadOnlySpan<byte> source, Span<byte> destination, int byteWidth, int height)
        {
            ValidateDimensions(source, destination, byteWidth, height);

            int rowBlocks = byteWidth / TileByteWidth;
            int colBlocks = height / TileHeight;
            int destOffset = 0;

            for (int by = 0; by < colBlocks; by++)
            {
                int baseRow = by * TileHeight;

                for (int bx = 0; bx < rowBlocks; bx++)
                {
                    int colByteOffset = bx * TileByteWidth;

                    for (int row = 0; row < TileHeight; row++)
                    {
                        int srcOffset = ((baseRow + row) * byteWidth) + colByteOffset;
                        source.Slice(srcOffset, TileByteWidth).CopyTo(destination.Slice(destOffset, TileByteWidth));
                        destOffset += TileByteWidth;
                    }
                }
            }
        }

        /// <summary>
        /// Unswizzles PSP 16x8-byte tiled texture data back into linear row-major layout.
        /// </summary>
        /// <param name="source">Swizzled source buffer.</param>
        /// <param name="destination">Linear destination buffer.</param>
        /// <param name="byteWidth">Row stride in bytes (must be a positive multiple of <c>16</c>).</param>
        /// <param name="height">Image height in rows (must be a positive multiple of <c>8</c>).</param>
        /// <remarks>
        /// Exact inverse of <see cref="Swizzle"/>.
        /// </remarks>
        public static void Unswizzle(ReadOnlySpan<byte> source, Span<byte> destination, int byteWidth, int height)
        {
            ValidateDimensions(source, destination, byteWidth, height);

            int rowBlocks = byteWidth / TileByteWidth;
            int colBlocks = height / TileHeight;
            int srcOffset = 0;

            for (int by = 0; by < colBlocks; by++)
            {
                int baseRow = by * TileHeight;

                for (int bx = 0; bx < rowBlocks; bx++)
                {
                    int colByteOffset = bx * TileByteWidth;

                    for (int row = 0; row < TileHeight; row++)
                    {
                        int destOffset = ((baseRow + row) * byteWidth) + colByteOffset;
                        source.Slice(srcOffset, TileByteWidth).CopyTo(destination.Slice(destOffset, TileByteWidth));
                        srcOffset += TileByteWidth;
                    }
                }
            }
        }

        #endregion

        #region Private Methods

        private static void ValidateDimensions(ReadOnlySpan<byte> source, Span<byte> destination, int byteWidth, int height)
        {
            if (byteWidth <= 0 || (byteWidth % TileByteWidth) != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(byteWidth), byteWidth, "Texture byte width must be a positive multiple of 16 bytes.");
            }

            if (height <= 0 || (height % TileHeight) != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(height), height, "Texture height must be a positive multiple of 8 rows.");
            }

            int requiredBytes = checked(byteWidth * height);

            if (source.Length < requiredBytes)
            {
                throw new ArgumentException($"Source buffer length ({source.Length} bytes) is smaller than required {requiredBytes} bytes.", nameof(source));
            }

            if (destination.Length < requiredBytes)
            {
                throw new ArgumentException($"Destination buffer length ({destination.Length} bytes) is smaller than required {requiredBytes} bytes.", nameof(destination));
            }

            if (source.Overlaps(destination))
            {
                throw new ArgumentException("Source and destination spans cannot overlap.", nameof(destination));
            }
        }

        #endregion
    }
}
