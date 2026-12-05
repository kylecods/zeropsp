using System;
using System.Text;

namespace ZeroPsp.Tools
{
    /// <summary>
    /// Represents a single key-value entry in a Sony PSP <c>PARAM.SFO</c> document.
    /// </summary>
    /// <remarks>
    /// Instances are immutable and validated upon construction so binary serialization cannot produce malformed SFO tables.
    /// </remarks>
    public sealed class SfoEntry
    {
        #region Fields

        private readonly SfoDataFormat _format;
        private readonly uint _intValue;
        private readonly string _key;
        private readonly uint _maxLength;
        private readonly string? _stringValue;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the SFO binary format for this entry.
        /// </summary>
        public SfoDataFormat Format => _format;

        /// <summary>
        /// Gets the 32-bit integer value when <see cref="Format"/> is <see cref="SfoDataFormat.Int32"/>.
        /// </summary>
        public uint IntValue => _intValue;

        /// <summary>
        /// Gets the unique SFO entry key name.
        /// </summary>
        public string Key => _key;

        /// <summary>
        /// Gets the allocated slot capacity in bytes inside the SFO data table.
        /// </summary>
        public uint MaxLength => _maxLength;

        /// <summary>
        /// Gets the UTF-8 string value when <see cref="Format"/> is <see cref="SfoDataFormat.Utf8"/> or <see cref="SfoDataFormat.Utf8Special"/>.
        /// </summary>
        public string? StringValue => _stringValue;

        #endregion

        #region Constructors

        private SfoEntry(string key, SfoDataFormat format, uint maxLength, string? stringValue, uint intValue)
        {
            _key = key;
            _format = format;
            _maxLength = maxLength;
            _stringValue = stringValue;
            _intValue = intValue;
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Creates a 32-bit integer (<c>0x0404</c>) SFO entry.
        /// </summary>
        /// <param name="key">The entry key name.</param>
        /// <param name="value">The 32-bit unsigned integer value.</param>
        /// <returns>
        /// A validated <see cref="SfoEntry"/> representing the integer value.
        /// </returns>
        /// <example>
        /// <code>
        /// SfoEntry bootable = SfoEntry.CreateInt32("BOOTABLE", 1u);
        /// </code>
        /// </example>
        /// <remarks>
        /// Integer entries always use a 4-byte slot length in the SFO data table.
        /// </remarks>
        public static SfoEntry CreateInt32(string key, uint value)
        {
            ValidateKey(key);

            return new SfoEntry(key, SfoDataFormat.Int32, 4u, null, value);
        }

        /// <summary>
        /// Creates a null-terminated UTF-8 string (<c>0x0204</c>) SFO entry.
        /// </summary>
        /// <param name="key">The entry key name.</param>
        /// <param name="value">The UTF-8 string value.</param>
        /// <param name="maxLength">Optional allocated byte capacity including the trailing null byte, or <c>0</c> to align the required length to 4 bytes.</param>
        /// <returns>
        /// A validated <see cref="SfoEntry"/> representing the string value.
        /// </returns>
        /// <example>
        /// <code>
        /// SfoEntry title = SfoEntry.CreateUtf8("TITLE", "ZeroPsp Sample", 128u);
        /// </code>
        /// </example>
        /// <remarks>
        /// Throws <see cref="ArgumentException"/> if <paramref name="value"/> contains embedded null characters or exceeds <paramref name="maxLength"/>.
        /// </remarks>
        public static SfoEntry CreateUtf8(string key, string value, uint maxLength = 0u)
        {
            ValidateKey(key);
            ArgumentNullException.ThrowIfNull(value);

            if (value.Contains('\0', StringComparison.Ordinal))
            {
                throw new ArgumentException("SFO UTF-8 string values cannot contain embedded null characters.", nameof(value));
            }

            uint requiredBytes = (uint)Encoding.UTF8.GetByteCount(value) + 1u;
            uint resolvedMax = ResolveMaxLength(requiredBytes, maxLength);

            return new SfoEntry(key, SfoDataFormat.Utf8, resolvedMax, value, 0u);
        }

        /// <summary>
        /// Creates a non-null-terminated UTF-8 special (<c>0x0004</c>) SFO entry.
        /// </summary>
        /// <param name="key">The entry key name.</param>
        /// <param name="value">The UTF-8 string value.</param>
        /// <param name="maxLength">Optional allocated byte capacity, or <c>0</c> to align the required byte length to 4 bytes.</param>
        /// <returns>
        /// A validated <see cref="SfoEntry"/> representing the special UTF-8 value.
        /// </returns>
        /// <remarks>
        /// Used for special binary-like UTF-8 fields where the length does not include a trailing null byte.
        /// </remarks>
        public static SfoEntry CreateUtf8Special(string key, string value, uint maxLength = 0u)
        {
            ValidateKey(key);
            ArgumentNullException.ThrowIfNull(value);

            uint requiredBytes = (uint)Encoding.UTF8.GetByteCount(value);
            uint resolvedMax = ResolveMaxLength(requiredBytes, maxLength);

            return new SfoEntry(key, SfoDataFormat.Utf8Special, resolvedMax, value, 0u);
        }

        /// <summary>
        /// Computes the actual encoded payload byte length for this entry.
        /// </summary>
        /// <returns>
        /// The encoded byte length excluding trailing slot padding.
        /// </returns>
        /// <remarks>
        /// Includes the null terminator for <see cref="SfoDataFormat.Utf8"/> entries and is always <c>4</c> for <see cref="SfoDataFormat.Int32"/>.
        /// </remarks>
        public uint GetDataLength()
        {
            uint length = _format switch
            {
                SfoDataFormat.Int32 => 4u,
                SfoDataFormat.Utf8 => (uint)Encoding.UTF8.GetByteCount(_stringValue ?? string.Empty) + 1u,
                SfoDataFormat.Utf8Special => (uint)Encoding.UTF8.GetByteCount(_stringValue ?? string.Empty),
                _ => throw new InvalidOperationException($"Unsupported SFO data format: 0x{(ushort)_format:X4}.")
            };

            return length;
        }

        #endregion

        #region Private Methods

        private static uint Align4(uint value)
        {
            uint remainder = value & 3u;
            uint aligned = remainder == 0u ? value : checked(value + (4u - remainder));

            return aligned;
        }

        private static uint ResolveMaxLength(uint requiredBytes, uint maxLength)
        {
            if (maxLength == 0u)
            {
                return Align4(requiredBytes);
            }

            if (maxLength < requiredBytes)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(maxLength),
                    maxLength,
                    $"Allocated SFO slot size ({maxLength} bytes) is smaller than required data length ({requiredBytes} bytes).");
            }

            return maxLength;
        }

        private static void ValidateKey(string key)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(key);

            if (key.Contains('\0', StringComparison.Ordinal))
            {
                throw new ArgumentException("SFO key names cannot contain null characters.", nameof(key));
            }
        }

        #endregion
    }
}
