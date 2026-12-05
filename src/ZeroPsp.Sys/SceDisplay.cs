namespace ZeroPsp.Sys
{
    /// <summary>
    /// Clean-room NID bindings for the PSP <c>sceDisplay</c> hardware display controller library.
    /// </summary>
    /// <remarks>
    /// Controls display mode initialization, framebuffer address presentation, VBlank synchronization, and VBlank counters.
    /// </remarks>
    [PspLibrary("sceDisplay", Flags = 0x4001)]
    public static unsafe partial class SceDisplay
    {
        #region Public Methods

        /// <summary>
        /// Retrieves the active display framebuffer parameters.
        /// </summary>
        /// <param name="topAddr">Receives the base pointer of the active framebuffer.</param>
        /// <param name="bufferWidth">Receives the framebuffer stride in pixels.</param>
        /// <param name="pixelFormat">Receives the active <see cref="PspDisplayPixelFormat"/> value.</param>
        /// <param name="sync">The synchronization mode query flag.</param>
        /// <returns>
        /// <c>0</c> on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0xEEDA2E54</c>.
        /// </remarks>
        [PspImport(Nid = 0xEEDA2E54u)]
        public static partial int sceDisplayGetFrameBuf(void** topAddr, int* bufferWidth, int* pixelFormat, int sync);

        /// <summary>
        /// Returns the cumulative vertical blank counter since boot.
        /// </summary>
        /// <returns>
        /// The vertical blank count.
        /// </returns>
        /// <remarks>
        /// NID <c>0x9C6EAAD7</c>.
        /// </remarks>
        [PspImport(Nid = 0x9C6EAAD7u)]
        public static partial uint sceDisplayGetVcount();

        /// <summary>
        /// Sets the active framebuffer address, stride, and pixel format.
        /// </summary>
        /// <param name="topAddr">Base pointer of the framebuffer in VRAM or main RAM (64-byte aligned).</param>
        /// <param name="bufferWidth">Stride of the framebuffer in pixels (typically <c>512</c>).</param>
        /// <param name="pixelFormat">Pixel format encoded as <see cref="PspDisplayPixelFormat"/>.</param>
        /// <param name="sync">Synchronization timing encoded as <see cref="PspDisplaySetBufSync"/>.</param>
        /// <returns>
        /// <c>0</c> on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0x289D82FE</c>.
        /// </remarks>
        [PspImport(Nid = 0x289D82FEu)]
        public static partial int sceDisplaySetFrameBuf(void* topAddr, int bufferWidth, int pixelFormat, int sync);

        /// <summary>
        /// Configures the PSP LCD display mode and resolution.
        /// </summary>
        /// <param name="mode">Display mode (<c>0</c> for standard LCD).</param>
        /// <param name="width">Horizontal resolution in pixels (typically <c>480</c>).</param>
        /// <param name="height">Vertical resolution in pixels (typically <c>272</c>).</param>
        /// <returns>
        /// <c>0</c> on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0x0E20F177</c>.
        /// </remarks>
        [PspImport(Nid = 0x0E20F177u)]
        public static partial int sceDisplaySetMode(int mode, int width, int height);

        /// <summary>
        /// Blocks the calling thread until the next vertical blank interval.
        /// </summary>
        /// <returns>
        /// <c>0</c> on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0x36CDFADE</c>.
        /// </remarks>
        [PspImport(Nid = 0x36CDFADEu)]
        public static partial int sceDisplayWaitVblank();

        /// <summary>
        /// Blocks the calling thread until the start of the next vertical blank interval.
        /// </summary>
        /// <returns>
        /// <c>0</c> on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0x984C27E7</c>.
        /// </remarks>
        [PspImport(Nid = 0x984C27E7u)]
        public static partial int sceDisplayWaitVblankStart();

        /// <summary>
        /// Blocks the calling thread until the next vertical blank interval while processing pending callbacks.
        /// </summary>
        /// <returns>
        /// <c>0</c> on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0x46F186C3</c>.
        /// </remarks>
        [PspImport(Nid = 0x46F186C3u)]
        public static partial int sceDisplayWaitVblankStartCB();

        #endregion
    }
}
