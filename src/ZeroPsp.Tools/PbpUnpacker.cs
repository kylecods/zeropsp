using System;
using System.Buffers.Binary;
using System.IO;

namespace ZeroPsp.Tools
{
    /// <summary>
    /// Unpacks Sony PSP <c>EBOOT.PBP</c> containers into <see cref="PbpArchive"/> instances.
    /// </summary>
    /// <remarks>
    /// Validates the 40-byte header magic, version, and monotonic section offset table before slicing payload buffers.
    /// </remarks>
    public static class PbpUnpacker
    {
        #region Fields

        private const int SectionCount = 8;

        #endregion

        #region Public Methods

        /// <summary>
        /// Unpacks a <c>EBOOT.PBP</c> binary buffer into a <see cref="PbpArchive"/>.
        /// </summary>
        /// <param name="data">The raw PBP bytes.</param>
        /// <returns>
        /// The extracted <see cref="PbpArchive"/>.
        /// </returns>
        /// <example>
        /// <code>
        /// PbpArchive archive = PbpUnpacker.Unpack(ebootBytes);
        /// SfoDocument sfo = SfoReader.Read(archive.ParamSfo);
        /// </code>
        /// </example>
        /// <remarks>
        /// Throws <see cref="InvalidDataException"/> if the header magic, version, or section offsets are invalid or out of bounds.
        /// </remarks>
        public static PbpArchive Unpack(ReadOnlySpan<byte> data)
        {
            if (data.Length < PbpPacker.HeaderSize)
            {
                throw new InvalidDataException($"PBP buffer is too small ({data.Length} bytes; minimum {PbpPacker.HeaderSize} bytes).");
            }

            uint magic = BinaryPrimitives.ReadUInt32LittleEndian(data[0..4]);

            if (magic != PbpPacker.Magic)
            {
                throw new InvalidDataException($"Invalid PBP magic: 0x{magic:X8} (expected 0x{PbpPacker.Magic:X8}).");
            }

            uint version = BinaryPrimitives.ReadUInt32LittleEndian(data[4..8]);

            if (version != PbpPacker.Version)
            {
                throw new InvalidDataException($"Unsupported PBP version: 0x{version:X8} (expected 0x{PbpPacker.Version:X8}).");
            }

            uint[] offsets = new uint[SectionCount];
            uint previousOffset = PbpPacker.HeaderSize;

            for (int i = 0; i < SectionCount; i++)
            {
                uint offset = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(8 + (i * 4), 4));

                if (offset < previousOffset || offset > (uint)data.Length)
                {
                    throw new InvalidDataException($"PBP section {i} offset ({offset}) is out of order or exceeds file size ({data.Length}).");
                }

                offsets[i] = offset;
                previousOffset = offset;
            }

            byte[][] sections = new byte[SectionCount][];

            for (int i = 0; i < SectionCount; i++)
            {
                int start = (int)offsets[i];
                int end = i < SectionCount - 1 ? (int)offsets[i + 1] : data.Length;
                sections[i] = data[start..end].ToArray();
            }

            return new PbpArchive(
                sections[0],
                sections[6],
                sections[1],
                sections[2],
                sections[3],
                sections[4],
                sections[5],
                sections[7]);
        }

        /// <summary>
        /// Reads and unpacks an <c>EBOOT.PBP</c> file from disk.
        /// </summary>
        /// <param name="inputPath">The path to the <c>EBOOT.PBP</c> file.</param>
        /// <returns>
        /// The extracted <see cref="PbpArchive"/>.
        /// </returns>
        /// <remarks>
        /// Throws <see cref="FileNotFoundException"/> if the input file does not exist.
        /// </remarks>
        public static PbpArchive UnpackFromFile(string inputPath)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(inputPath);

            byte[] bytes = File.ReadAllBytes(inputPath);

            return Unpack(bytes);
        }

        #endregion
    }
}
