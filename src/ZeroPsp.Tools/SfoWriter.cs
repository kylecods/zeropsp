using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace ZeroPsp.Tools
{
    /// <summary>
    /// Serializes <see cref="SfoDocument"/> instances into the Sony PSP <c>PARAM.SFO</c> binary format.
    /// </summary>
    /// <remarks>
    /// Writes a 20-byte <c>\0PSF</c> header, sorted 16-byte index entries, a null-terminated key table, and a 4-byte aligned data table.
    /// </remarks>
    public static class SfoWriter
    {
        #region Fields

        /// <summary>
        /// SFO magic header (<c>\0PSF</c> in little-endian <c>0x46535000</c>).
        /// </summary>
        public const uint Magic = 0x46535000u;

        private const int HeaderSize = 20;
        private const int IndexEntrySize = 16;

        #endregion

        #region Public Methods

        /// <summary>
        /// Serializes an <see cref="SfoDocument"/> to a <see cref="byte"/> array.
        /// </summary>
        /// <param name="document">The document to serialize.</param>
        /// <returns>
        /// The encoded <c>PARAM.SFO</c> binary payload.
        /// </returns>
        /// <example>
        /// <code>
        /// SfoDocument document = SfoDocument.CreateHomebrew("Hello PSP");
        /// byte[] payload = SfoWriter.Write(document);
        /// </code>
        /// </example>
        /// <remarks>
        /// All index entries are written in ordinal key order with 4-byte aligned data slots.
        /// </remarks>
        public static byte[] Write(SfoDocument document)
        {
            ArgumentNullException.ThrowIfNull(document);

            IReadOnlyList<SfoEntry> entries = document.Entries;
            int entryCount = entries.Count;
            int keyTableStart = HeaderSize + (entryCount * IndexEntrySize);

            int[] keyOffsets = new int[entryCount];
            byte[][] keyBytes = new byte[entryCount][];
            int keyTableCursor = 0;

            for (int i = 0; i < entryCount; i++)
            {
                keyOffsets[i] = keyTableCursor;
                byte[] utf8Key = Encoding.UTF8.GetBytes(entries[i].Key);
                keyBytes[i] = utf8Key;
                keyTableCursor += utf8Key.Length + 1;
            }

            if (keyTableCursor > ushort.MaxValue)
            {
                throw new InvalidOperationException("SFO key table exceeds the 16-bit key offset limit.");
            }

            int dataTableStart = Align4(keyTableStart + keyTableCursor);

            uint[] dataOffsets = new uint[entryCount];
            uint[] dataLengths = new uint[entryCount];
            uint dataTableCursor = 0u;

            for (int i = 0; i < entryCount; i++)
            {
                SfoEntry entry = entries[i];
                dataOffsets[i] = dataTableCursor;
                dataLengths[i] = entry.GetDataLength();

                uint slotStride = Align4(entry.MaxLength);
                checked
                {
                    dataTableCursor += slotStride;
                }
            }

            int totalSize = checked(dataTableStart + (int)dataTableCursor);
            byte[] buffer = new byte[totalSize];
            Span<byte> span = buffer;

            BinaryPrimitives.WriteUInt32LittleEndian(span[0..4], Magic);
            BinaryPrimitives.WriteUInt32LittleEndian(span[4..8], document.Version);
            BinaryPrimitives.WriteUInt32LittleEndian(span[8..12], (uint)keyTableStart);
            BinaryPrimitives.WriteUInt32LittleEndian(span[12..16], (uint)dataTableStart);
            BinaryPrimitives.WriteUInt32LittleEndian(span[16..20], (uint)entryCount);

            for (int i = 0; i < entryCount; i++)
            {
                SfoEntry entry = entries[i];
                int indexPos = HeaderSize + (i * IndexEntrySize);

                BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(indexPos, 2), (ushort)keyOffsets[i]);
                BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(indexPos + 2, 2), (ushort)entry.Format);
                BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(indexPos + 4, 4), dataLengths[i]);
                BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(indexPos + 8, 4), entry.MaxLength);
                BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(indexPos + 12, 4), dataOffsets[i]);

                int keyDest = keyTableStart + keyOffsets[i];
                keyBytes[i].CopyTo(span.Slice(keyDest));
                buffer[keyDest + keyBytes[i].Length] = 0;

                int dataDest = dataTableStart + (int)dataOffsets[i];
                WriteEntryData(entry, span.Slice(dataDest, (int)entry.MaxLength));
            }

            return buffer;
        }

        /// <summary>
        /// Serializes an <see cref="SfoDocument"/> directly to a file on disk.
        /// </summary>
        /// <param name="document">The document to serialize.</param>
        /// <param name="outputPath">The destination <c>PARAM.SFO</c> file path.</param>
        /// <remarks>
        /// Creates parent directories if they do not already exist.
        /// </remarks>
        public static void WriteToFile(SfoDocument document, string outputPath)
        {
            ArgumentNullException.ThrowIfNull(document);
            ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);

            string? directory = Path.GetDirectoryName(outputPath);

            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            byte[] payload = Write(document);
            File.WriteAllBytes(outputPath, payload);
        }

        #endregion

        #region Private Methods

        private static int Align4(int value)
        {
            int remainder = value & 3;
            int aligned = remainder == 0 ? value : checked(value + (4 - remainder));

            return aligned;
        }

        private static uint Align4(uint value)
        {
            uint remainder = value & 3u;
            uint aligned = remainder == 0u ? value : checked(value + (4u - remainder));

            return aligned;
        }

        private static void WriteEntryData(SfoEntry entry, Span<byte> destination)
        {
            switch (entry.Format)
            {
                case SfoDataFormat.Int32:
                    BinaryPrimitives.WriteUInt32LittleEndian(destination[0..4], entry.IntValue);
                    break;
                case SfoDataFormat.Utf8:
                case SfoDataFormat.Utf8Special:
                    string text = entry.StringValue ?? string.Empty;
                    _ = Encoding.UTF8.GetBytes(text, destination);
                    break;
                default:
                    throw new InvalidOperationException($"Unsupported SFO data format: 0x{(ushort)entry.Format:X4}.");
            }
        }

        #endregion
    }
}
