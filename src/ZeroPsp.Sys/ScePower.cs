namespace ZeroPsp.Sys
{
    /// <summary>
    /// Clean-room NID bindings for the PSP <c>scePower</c> clock frequency and battery management library.
    /// </summary>
    /// <remarks>
    /// Controls CPU/bus clock scaling (up to 333/166 MHz) and power status queries.
    /// </remarks>
    [PspLibrary("scePower", Flags = 0x4001)]
    public static partial class ScePower
    {
        #region Public Methods

        /// <summary>
        /// Returns the remaining battery charge percentage (<c>0</c>–<c>100</c>).
        /// </summary>
        /// <returns>
        /// The battery percentage, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0x2085D15D</c>.
        /// </remarks>
        [PspImport(Nid = 0x2085D15Du)]
        public static partial int scePowerGetBatteryLifePercent();

        /// <summary>
        /// Returns whether the battery is currently charging.
        /// </summary>
        /// <returns>
        /// <c>1</c> if charging, <c>0</c> if not charging, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0x1E490401</c>.
        /// </remarks>
        [PspImport(Nid = 0x1E490401u)]
        public static partial int scePowerIsBatteryCharging();

        /// <summary>
        /// Registers a power state notification callback in the specified slot.
        /// </summary>
        /// <param name="slot">Callback slot index (<c>0</c>–<c>15</c>, or <c>-1</c> for auto).</param>
        /// <param name="cbid">Callback UID returned by <c>ThreadManForUser.sceKernelCreateCallback</c>.</param>
        /// <returns>
        /// The assigned slot index on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0x04B7766E</c>.
        /// </remarks>
        [PspImport(Nid = 0x04B7766Eu)]
        public static partial int scePowerRegisterCallback(int slot, int cbid);

        /// <summary>
        /// Sets the PSP PLL, CPU, and main bus clock frequencies in MHz.
        /// </summary>
        /// <param name="pllFreq">PLL frequency in MHz (typically <c>333</c> or <c>222</c>).</param>
        /// <param name="cpuFreq">CPU clock frequency in MHz (<c>1</c>–<c>333</c>).</param>
        /// <param name="busFreq">Bus clock frequency in MHz (<c>1</c>–<c>166</c>).</param>
        /// <returns>
        /// <c>0</c> on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0x737486F2</c>.
        /// </remarks>
        [PspImport(Nid = 0x737486F2u)]
        public static partial int scePowerSetClockFrequency(int pllFreq, int cpuFreq, int busFreq);

        #endregion
    }
}
