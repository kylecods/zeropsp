namespace ZeroPsp.Sys
{
    /// <summary>
    /// Clean-room NID bindings for the PSP <c>sceCtrl</c> controller input driver.
    /// </summary>
    /// <remarks>
    /// Configures controller polling mode and reads digital/analog button samples into <see cref="SceCtrlData"/>.
    /// </remarks>
    [PspLibrary("sceCtrl", Flags = 0x4001)]
    public static unsafe partial class SceCtrl
    {
        #region Public Methods

        /// <summary>
        /// Peeks controller samples without blocking for the next sampling cycle.
        /// </summary>
        /// <param name="padData">Pointer to destination <see cref="SceCtrlData"/> buffer.</param>
        /// <param name="count">Number of samples to read (typically <c>1</c>).</param>
        /// <returns>
        /// The number of samples read on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0x3A622550</c>.
        /// </remarks>
        [PspImport(Nid = 0x3A622550u)]
        public static partial int sceCtrlPeekBufferPositive(SceCtrlData* padData, int count);

        /// <summary>
        /// Reads controller samples, blocking until the next sampling update.
        /// </summary>
        /// <param name="padData">Pointer to destination <see cref="SceCtrlData"/> buffer.</param>
        /// <param name="count">Number of samples to read (typically <c>1</c>).</param>
        /// <returns>
        /// The number of samples read on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0x1F803938</c>.
        /// </remarks>
        [PspImport(Nid = 0x1F803938u)]
        public static partial int sceCtrlReadBufferPositive(SceCtrlData* padData, int count);

        /// <summary>
        /// Sets the controller sampling interval in microseconds (<c>0</c> for every VSync).
        /// </summary>
        /// <param name="cycle">Sampling cycle (<c>0</c> for VSync).</param>
        /// <returns>
        /// The previous sampling cycle, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0x6A2774F3</c>.
        /// </remarks>
        [PspImport(Nid = 0x6A2774F3u)]
        public static partial int sceCtrlSetSamplingCycle(int cycle);

        /// <summary>
        /// Sets the controller sampling mode (<see cref="PspCtrlMode.Digital"/> or <see cref="PspCtrlMode.Analog"/>).
        /// </summary>
        /// <param name="mode">Controller mode value.</param>
        /// <returns>
        /// The previous sampling mode, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0x1F4011E6</c>.
        /// </remarks>
        [PspImport(Nid = 0x1F4011E6u)]
        public static partial int sceCtrlSetSamplingMode(int mode);

        #endregion
    }
}
