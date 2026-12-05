namespace ZeroPsp.Sys
{
    /// <summary>
    /// Specifies when <c>sceDisplaySetFrameBuf</c> applies framebuffer address updates.
    /// </summary>
    /// <remarks>
    /// Used as the <c>sync</c> argument to <see cref="SceDisplay.sceDisplaySetFrameBuf"/>.
    /// </remarks>
    public enum PspDisplaySetBufSync : int
    {
        /// <summary>
        /// Apply the framebuffer address update immediately.
        /// </summary>
        Immediate = 0,

        /// <summary>
        /// Apply the framebuffer address update on the next vertical blank interval.
        /// </summary>
        NextVblank = 1
    }
}
