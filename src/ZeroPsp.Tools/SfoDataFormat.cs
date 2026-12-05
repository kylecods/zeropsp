namespace ZeroPsp.Tools
{
    /// <summary>
    /// Identifies the binary encoding of a value stored in a Sony PSP <c>PARAM.SFO</c> data table.
    /// </summary>
    /// <remarks>
    /// Values correspond directly to the 16-bit <c>data_fmt</c> field in each SFO index entry.
    /// </remarks>
    public enum SfoDataFormat : ushort
    {
        /// <summary>
        /// UTF-8 character data without a required trailing null terminator (<c>0x0004</c>).
        /// </summary>
        Utf8Special = 0x0004,

        /// <summary>
        /// Null-terminated UTF-8 string (<c>0x0204</c>).
        /// </summary>
        Utf8 = 0x0204,

        /// <summary>
        /// 32-bit unsigned little-endian integer (<c>0x0404</c>).
        /// </summary>
        Int32 = 0x0404
    }
}
