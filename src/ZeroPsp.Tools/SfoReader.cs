using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace ZeroPsp.Tools
{
    /// <summary>
    /// Parses Sony PSP <c>PARAM.SFO</c> binary files into validated <see cref="SfoDocument"/> instances.
    /// </summary>
    /// <remarks>
    /// Performs strict fail-first header, offset, alignment, and payload bounds checks before decoding strings or integers.
    /// </remarks>
    public static class SfoReader
    {
        #region Fields

        private const int HeaderSize = 20;
        private const int IndexEntrySize = 16;

        #endregion

        #region Public Methods

        /// <summary>
        /// Reads and validates a <c>PARAM.SFO</c> binary payload.
        /// </summary>
        /// <param name="data">The raw <c>PARAM.SFO</c> bytes.</param>
        /// <returns>
        /// The parsed <see cref="SfoDocument"/>.
        /// </returns>
        /// <example>
        /// <code>
        /// SfoDocument document = SfoReader.Read(sfoBytes);
        /// string title = document.GetString("TITLE");
        /// </code>
        /// </example>
        /// <remarks>
        /// Throws <see cref="InvalidDataException"/> if the magic, version, table offsets, key terminators, duplicate keys, or entry bounds are invalid.
        /// </remarks>
        public static SfoDocument Read(ReadOnlySpan<byte> data)
        {
            if (data.Length < HeaderSize)
            {
                throw new InvalidDataException($"SFO buffer is too small ({data.Length} bytes; minimum {HeaderSize} bytes).");
            }

            uint magic = BinaryPrimitives.ReadUInt32LittleEndian(data[0..4]);

            if (magic != SfoWriter.Magic)
            {
                throw new InvalidDataException($"Invalid SFO magic: 0x{magic:X8} (expected 0x{SfoWriter.Magic:X8}).");
            }

            uint version = BinaryPrimitives.ReadUInt32LittleEndian(data[4..8]);

            if (version != SfoDocument.DefaultVersion)
            {
                throw new InvalidDataException($"Unsupported SFO version: 0x{version:X8} (expected 0x{SfoDocument.DefaultVersion:X8}).");
            }

            uint keyTableStart = BinaryPrimitives.ReadUInt32LittleEndian(data[8..12]);
            uint dataTableStart = BinaryPrimitives.ReadUInt32LittleEndian(data[12..16]);
            uint entryCount = BinaryPrimitives.ReadUInt32LittleEndian(data[16..20]);

            ulong indexTableEnd = HeaderSize + ((ulong)entryCount * IndexEntrySize);

            if (keyTableStart < HeaderSize || keyTableStart > (uint)data.Length)
            {
                throw new InvalidDataException($"SFO keyTableStart ({keyTableStart}) is out of bounds.");
            }

            if (indexTableEnd > keyTableStart)
            {
                throw new InvalidDataException($"SFO index table (end {indexTableEnd}) overlaps key table (start {keyTableStart}).");
            }

            if (dataTableStart < keyTableStart || dataTableStart > (uint)data.Length)
            {
                throw new InvalidDataException($"SFO dataTableStart ({dataTableStart}) is out of bounds.");
            }

            if ((dataTableStart & 3u) != 0u)
            {
                throw new InvalidDataException($"SFO dataTableStart (0x{dataTableStart:X}) is not 4-byte aligned.");
            }

            List<SfoEntry> entries = new((int)entryCount);
            HashSet<string> seenKeys = new(StringComparer.Ordinal);

            for (uint i = 0u; i < entryCount; i++)
            {
                int indexPos = checked((int)(HeaderSize + (i * IndexEntrySize)));

                ushort keyOffset = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(indexPos, 2));
                ushort rawFormat = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(indexPos + 2, 2));
                uint dataLength = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(indexPos + 4, 4));
                uint dataMaxLength = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(indexPos + 8, 4));
                uint dataOffset = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(indexPos + 12, 4));

                ulong keyStart = (ulong)keyTableStart + keyOffset;

                if (keyStart >= dataTableStart)
                {
                    throw new InvalidDataException($"SFO entry {i} key offset ({keyOffset}) exceeds key table bounds.");
                }

                ReadOnlySpan<byte> keySearchSpan = data.Slice((int)keyStart, (int)(dataTableStart - keyStart));
                int keyNullIndex = keySearchSpan.IndexOf((byte)0);

                if (keyNullIndex <= 0)
                {
                    throw new InvalidDataException($"SFO entry {i} key is empty or missing null terminator.");
                }

                string key = Encoding.UTF8.GetString(keySearchSpan[..keyNullIndex]);

                if (string.IsNullOrWhiteSpace(key))
                {
                    throw new InvalidDataException($"SFO entry {i} key cannot be whitespace.");
                }

                if (!seenKeys.Add(key))
                {
                    throw new InvalidDataException($"SFO contains duplicate key '{key}'.");
                }

                if (dataLength > dataMaxLength)
                {
                    throw new InvalidDataException($"SFO entry '{key}' has dataLength ({dataLength}) exceeding dataMaxLength ({dataMaxLength}).");
                }

                ulong valueStart = (ulong)dataTableStart + dataOffset;
                ulong valueEnd = valueStart + dataMaxLength;

                if (valueEnd > (ulong)data.Length)
                {
                    throw new InvalidDataException($"SFO entry '{key}' data range [{valueStart}..{valueEnd}) exceeds file length ({data.Length}).");
                }

                ReadOnlySpan<byte> valueSlice = data.Slice((int)valueStart, (int)dataLength);
                SfoDataFormat format = (SfoDataFormat)rawFormat;

                SfoEntry entry = format switch
                {
                    SfoDataFormat.Int32 => ParseInt32Entry(key, valueSlice, dataMaxLength),
                    SfoDataFormat.Utf8 => ParseUtf8Entry(key, valueSlice, dataMaxLength),
                    SfoDataFormat.Utf8Special => SfoEntry.CreateUtf8Special(key, Encoding.UTF8.GetString(valueSlice), dataMaxLength),
                    _ => throw new InvalidDataException($"SFO entry '{key}' has unsupported data format 0x{rawFormat:X4}.")
                };

                entries.Add(entry);
            }

            return new SfoDocument(entries, version);
        }

        /// <summary>
        /// Reads and parses a <c>PARAM.SFO</c> file from disk.
        /// </summary>
        /// <param name="inputPath">The path to the <c>PARAM.SFO</c> file.</param>
        /// <returns>
        /// The parsed <see cref="SfoDocument"/>.
        /// </returns>
        /// <remarks>
        /// Throws <see cref="FileNotFoundException"/> if the path does not exist.
        /// </remarks>
        public static SfoDocument ReadFromFile(string inputPath)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(inputPath);

            byte[] bytes = File.ReadAllBytes(inputPath);

            return Read(bytes);
        }

        #endregion

        #region Private Methods

        private static SfoEntry ParseInt32Entry(string key, ReadOnlySpan<byte> valueSlice, uint maxLength)
        {
            if (valueSlice.Length != 4)
            {
                throw new InvalidDataException($"SFO Int32 entry '{key}' must have dataLength 4 (found {valueSlice.Length}).");
            }

            if (maxLength != 4u)
            {
                throw new InvalidDataException($"SFO Int32 entry '{key}' must have dataMaxLength 4 (found {maxLength}).");
            }

            uint value = BinaryPrimitives.ReadUInt32LittleEndian(valueSlice);

            return SfoEntry.CreateInt32(key, value);
        }

        private static SfoEntry ParseUtf8Entry(string key, ReadOnlySpan<byte> valueSlice, uint maxLength)
        {
            if (valueSlice.Length == 0 || valueSlice[^1] != 0)
            {
                throw new InvalidDataException($"SFO UTF-8 entry '{key}' is missing its trailing null terminator.");
            }

            if (valueSlice[..^1].IndexOf((byte)0) >= 0)
            {
                throw new InvalidDataException($"SFO UTF-8 entry '{key}' contains embedded null characters.");
            }

            string text = Encoding.UTF8.GetString(valueSlice[..^1]);

            return SfoEntry.CreateUtf8(key, text, maxLength);
        }

        #endregion
    }
}
