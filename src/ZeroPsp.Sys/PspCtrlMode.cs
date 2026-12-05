namespace ZeroPsp.Sys
{
    /// <summary>
    /// Specifies the sampling mode for <c>sceCtrlSetSamplingMode</c>.
    /// </summary>
    /// <remarks>
    /// Analog mode must be enabled to receive meaningful <see cref="SceCtrlData.Lx"/> and <see cref="SceCtrlData.Ly"/> readings.
    /// </remarks>
    public enum PspCtrlMode : int
    {
        /// <summary>
        /// Digital buttons only.
        /// </summary>
        Digital = 0,

        /// <summary>
        /// Digital buttons plus analog stick axes.
        /// </summary>
        Analog = 1
    }
}
