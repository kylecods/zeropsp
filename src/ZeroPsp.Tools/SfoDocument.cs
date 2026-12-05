using System;
using System.Collections.Generic;

namespace ZeroPsp.Tools
{
    /// <summary>
    /// Represents an in-memory Sony PSP <c>PARAM.SFO</c> parameter document.
    /// </summary>
    /// <remarks>
    /// Entries are stored sorted in ordinal key order and validated against duplicate keys.
    /// </remarks>
    public sealed class SfoDocument
    {
        #region Fields

        /// <summary>
        /// Standard PSP <c>PARAM.SFO</c> format version (<c>1.1</c> encoded as <c>0x00000101</c>).
        /// </summary>
        public const uint DefaultVersion = 0x00000101u;

        private readonly IReadOnlyList<SfoEntry> _entries;
        private readonly Dictionary<string, SfoEntry> _entryMap;
        private readonly uint _version;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the sorted list of entries contained in this SFO document.
        /// </summary>
        public IReadOnlyList<SfoEntry> Entries => _entries;

        /// <summary>
        /// Gets the SFO binary format version number.
        /// </summary>
        public uint Version => _version;

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new <see cref="SfoDocument"/> from a collection of entries.
        /// </summary>
        /// <param name="entries">The entries to include in the document.</param>
        /// <param name="version">The SFO format version, defaulting to <see cref="DefaultVersion"/>.</param>
        /// <remarks>
        /// Duplicate keys are rejected immediately using ordinal comparison.
        /// </remarks>
        public SfoDocument(IEnumerable<SfoEntry> entries, uint version = DefaultVersion)
        {
            ArgumentNullException.ThrowIfNull(entries);

            Dictionary<string, SfoEntry> map = new(StringComparer.Ordinal);
            List<SfoEntry> sorted = [];

            foreach (SfoEntry entry in entries)
            {
                ArgumentNullException.ThrowIfNull(entry);

                if (!map.TryAdd(entry.Key, entry))
                {
                    throw new ArgumentException($"Duplicate SFO key '{entry.Key}'.", nameof(entries));
                }

                sorted.Add(entry);
            }

            sorted.Sort(static (left, right) => string.CompareOrdinal(left.Key, right.Key));

            _entryMap = map;
            _entries = sorted;
            _version = version;
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Creates a standard PSP Homebrew <c>PARAM.SFO</c> document with required system metadata entries.
        /// </summary>
        /// <param name="title">The homebrew title displayed in the PSP XMB (max 127 UTF-8 bytes).</param>
        /// <param name="discId">The 9-character product/disc identifier (max 15 UTF-8 bytes).</param>
        /// <param name="discVersion">The application version string such as <c>"1.00"</c> (max 7 UTF-8 bytes).</param>
        /// <param name="category">The PSP XMB category code, defaulting to <c>"MG"</c> for Memory Stick Game.</param>
        /// <param name="bootable">The <c>BOOTABLE</c> flag, defaulting to <c>1</c>.</param>
        /// <param name="parentalLevel">The <c>PARENTAL_LEVEL</c> rating, defaulting to <c>1</c>.</param>
        /// <param name="pspSystemVersion">The minimum firmware version string, defaulting to <c>"1.00"</c>.</param>
        /// <param name="region">The region bitmask, defaulting to <c>0x8000</c> (region-free homebrew).</param>
        /// <returns>
        /// A populated <see cref="SfoDocument"/> ready for binary serialization.
        /// </returns>
        /// <example>
        /// <code>
        /// SfoDocument sfo = SfoDocument.CreateHomebrew("My ZeroC# Homebrew");
        /// byte[] bytes = SfoWriter.Write(sfo);
        /// </code>
        /// </example>
        /// <remarks>
        /// Produces the standard PSP homebrew key set: <c>BOOTABLE</c>, <c>CATEGORY</c>, <c>DISC_ID</c>, <c>DISC_VERSION</c>, <c>PARENTAL_LEVEL</c>, <c>PSP_SYSTEM_VER</c>, <c>REGION</c>, and <c>TITLE</c>.
        /// </remarks>
        public static SfoDocument CreateHomebrew(
            string title,
            string discId = "UCJS10041",
            string discVersion = "1.00",
            string category = "MG",
            uint bootable = 1u,
            uint parentalLevel = 1u,
            string pspSystemVersion = "1.00",
            uint region = 0x8000u)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(title);
            ArgumentException.ThrowIfNullOrWhiteSpace(discId);
            ArgumentException.ThrowIfNullOrWhiteSpace(discVersion);
            ArgumentException.ThrowIfNullOrWhiteSpace(category);
            ArgumentException.ThrowIfNullOrWhiteSpace(pspSystemVersion);

            SfoEntry[] entries =
            [
                SfoEntry.CreateInt32("BOOTABLE", bootable),
                SfoEntry.CreateUtf8("CATEGORY", category, 4u),
                SfoEntry.CreateUtf8("DISC_ID", discId, 16u),
                SfoEntry.CreateUtf8("DISC_VERSION", discVersion, 8u),
                SfoEntry.CreateInt32("PARENTAL_LEVEL", parentalLevel),
                SfoEntry.CreateUtf8("PSP_SYSTEM_VER", pspSystemVersion, 8u),
                SfoEntry.CreateInt32("REGION", region),
                SfoEntry.CreateUtf8("TITLE", title, 128u)
            ];

            return new SfoDocument(entries, DefaultVersion);
        }

        /// <summary>
        /// Retrieves the string value of a UTF-8 entry by key.
        /// </summary>
        /// <param name="key">The entry key name.</param>
        /// <returns>
        /// The string value associated with <paramref name="key"/>.
        /// </returns>
        /// <remarks>
        /// Throws <see cref="KeyNotFoundException"/> if missing or <see cref="InvalidOperationException"/> if the entry is an integer.
        /// </remarks>
        public string GetString(string key)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(key);

            if (!_entryMap.TryGetValue(key, out SfoEntry? entry))
            {
                throw new KeyNotFoundException($"SFO key '{key}' was not found.");
            }

            if (entry.Format == SfoDataFormat.Int32 || entry.StringValue is null)
            {
                throw new InvalidOperationException($"SFO key '{key}' is not a string entry.");
            }

            return entry.StringValue;
        }

        /// <summary>
        /// Retrieves the 32-bit unsigned integer value of an integer entry by key.
        /// </summary>
        /// <param name="key">The entry key name.</param>
        /// <returns>
        /// The unsigned integer value associated with <paramref name="key"/>.
        /// </returns>
        /// <remarks>
        /// Throws <see cref="KeyNotFoundException"/> if missing or <see cref="InvalidOperationException"/> if the entry is a string.
        /// </remarks>
        public uint GetUInt32(string key)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(key);

            if (!_entryMap.TryGetValue(key, out SfoEntry? entry))
            {
                throw new KeyNotFoundException($"SFO key '{key}' was not found.");
            }

            if (entry.Format != SfoDataFormat.Int32)
            {
                throw new InvalidOperationException($"SFO key '{key}' is not an Int32 entry.");
            }

            return entry.IntValue;
        }

        /// <summary>
        /// Attempts to look up an entry by key.
        /// </summary>
        /// <param name="key">The entry key name.</param>
        /// <param name="entry">When this method returns, contains the matching entry if found; otherwise, <see langword="null"/>.</param>
        /// <returns>
        /// <see langword="true"/> if the key exists; otherwise, <see langword="false"/>.
        /// </returns>
        /// <remarks>
        /// Lookup uses ordinal string comparison matching SFO binary key sorting.
        /// </remarks>
        public bool TryGetEntry(string key, out SfoEntry? entry)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(key);

            return _entryMap.TryGetValue(key, out entry);
        }

        #endregion
    }
}
