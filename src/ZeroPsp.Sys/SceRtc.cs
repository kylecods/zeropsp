namespace ZeroPsp.Sys
{
    /// <summary>
    /// Clean-room NID bindings for the PSP <c>sceRtc</c> real-time clock and high-resolution timer library.
    /// </summary>
    /// <remarks>
    /// Provides microsecond tick counters and local calendar clock queries.
    /// </remarks>
    [PspLibrary("sceRtc", Flags = 0x4001)]
    public static unsafe partial class SceRtc
    {
        #region Public Methods

        /// <summary>
        /// Reads the current local calendar date and time into <paramref name="time"/>.
        /// </summary>
        /// <param name="time">Pointer to destination <see cref="ScePspDateTime"/> structure.</param>
        /// <returns>
        /// <c>0</c> on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0xE7C27D1B</c>.
        /// </remarks>
        [PspImport(Nid = 0xE7C27D1Bu)]
        public static partial int sceRtcGetCurrentClockLocalTime(ScePspDateTime* time);

        /// <summary>
        /// Reads the current 64-bit RTC tick counter.
        /// </summary>
        /// <param name="tick">Pointer to destination 64-bit tick variable.</param>
        /// <returns>
        /// <c>0</c> on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0x3F7AD767</c>.
        /// </remarks>
        [PspImport(Nid = 0x3F7AD767u)]
        public static partial int sceRtcGetCurrentTick(ulong* tick);

        /// <summary>
        /// Returns the number of RTC ticks per second (typically <c>1,000,000</c>).
        /// </summary>
        /// <returns>
        /// Tick resolution in ticks per second.
        /// </returns>
        /// <remarks>
        /// NID <c>0xC41C2853</c>.
        /// </remarks>
        [PspImport(Nid = 0xC41C2853u)]
        public static partial uint sceRtcGetTickResolution();

        #endregion
    }
}
