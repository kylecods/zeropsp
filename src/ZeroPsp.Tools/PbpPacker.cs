using System;
using System.Buffers.Binary;
using System.IO;

namespace ZeroPsp.Tools
{
    /// <summary>
    /// Packs a <see cref="PbpArchive"/> into a Sony PSP <c>EBOOT.PBP</c> container binary.
    /// </summary>
    /// <remarks>
    /// Emits the 40-byte <c>\0PBP</c> header followed immediately by the concatenated section payloads.
    /// </remarks>
    public static class PbpPacker
    {
        #region Fields

        /// <summary>
        /// Standard PBP header size in bytes (4-byte magic + 4-byte version + 8 * 4-byte offsets).
        /// </summary>
        public const int HeaderSize = 40;

        /// <summary>
        /// PBP container magic (<c>\0PBP</c> in little-endian <c>0x50425000</c>).
        /// </summary>
        public const uint Magic = 0x50425000u;

        /// <summary>
        /// Standard PBP container version (<c>0x00010000</c>).
        /// </summary>
        public const uint Version = 0x00010000u;

        #endregion

        #region Public Methods

        /// <summary>
        /// Packs the given <see cref="PbpArchive"/> into an in-memory <c>EBOOT.PBP</c> byte array.
        /// </summary>
        /// <param name="archive">The archive sections to pack.</param>
        /// <returns>
        /// The serialized <c>EBOOT.PBP</c> binary.
        /// </returns>
        /// <example>
        /// <code>
        /// PbpArchive archive = new(sfoBytes, prxBytes);
        /// byte[] eboot = PbpPacker.Pack(archive);
        /// </code>
        /// </example>
        /// <remarks>
        /// Empty optional slots share the byte offset of the following section (or end-of-file for trailing empty slots).
        /// </remarks>
        public static byte[] Pack(PbpArchive archive)
        {
            ArgumentNullException.ThrowIfNull(archive);

            byte[][] sections = archive.GetOrderedSections();
            long totalSizeLong = HeaderSize;

            for (int i = 0; i < sections.Length; i++)
            {
                totalSizeLong += sections[i].Length;
            }

            if (totalSizeLong > int.MaxValue)
            {
                throw new InvalidOperationException($"Total PBP size ({totalSizeLong} bytes) exceeds supported buffer capacity.");
            }

            byte[] output = new byte[(int)totalSizeLong];
            Span<byte> span = output;

            BinaryPrimitives.WriteUInt32LittleEndian(span[0..4], Magic);
            BinaryPrimitives.WriteUInt32LittleEndian(span[4..8], Version);

            uint cursor = HeaderSize;

            for (int i = 0; i < sections.Length; i++)
            {
                BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(8 + (i * 4), 4), cursor);

                byte[] section = sections[i];

                if (section.Length > 0)
                {
                    section.CopyTo(span.Slice((int)cursor));
                    cursor += (uint)section.Length;
                }
            }

            return output;
        }

        /// <summary>
        /// Packs the given <see cref="PbpArchive"/> and writes it to disk.
        /// </summary>
        /// <param name="archive">The archive sections to pack.</param>
        /// <param name="outputPath">The destination <c>EBOOT.PBP</c> file path.</param>
        /// <remarks>
        /// Creates parent directories if they do not exist.
        /// </remarks>
        public static void PackToFile(PbpArchive archive, string outputPath)
        {
            ArgumentNullException.ThrowIfNull(archive);
            ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);

            string? directory = Path.GetDirectoryName(outputPath);

            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            byte[] bytes = Pack(archive);
            File.WriteAllBytes(outputPath, bytes);
        }

        #endregion
    }
}
