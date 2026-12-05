namespace ZeroPsp.Sys
{
    /// <summary>
    /// Specifies pixel formats supported by the PlayStation Portable display hardware (<c>sceDisplay</c>).
    /// </summary>
    /// <remarks>
    /// Values match the hardware <c>PspDisplayPixelFormats</c> enumeration.
    /// </remarks>
    public enum PspDisplayPixelFormat : int
    {
        /// <summary>
        /// 16-bit RGB 5:6:5 format.
        /// </summary>
        Psm5650 = 0,

        /// <summary>
        /// 16-bit RGBA 5:5:5:1 format.
        /// </summary>
        Psm5551 = 1,

        /// <summary>
        /// 16-bit RGBA 4:4:4:4 format.
        /// </summary>
        Psm4444 = 2,

        /// <summary>
        /// 32-bit RGBA 8:8:8:8 format.
        /// </summary>
        Psm8888 = 3
    }
}
