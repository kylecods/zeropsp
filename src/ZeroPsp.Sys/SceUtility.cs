namespace ZeroPsp.Sys
{
    /// <summary>
    /// Clean-room NID bindings for the PSP <c>sceUtility</c> system dialog library.
    /// </summary>
    /// <remarks>
    /// Drives native PSP message dialogs (<c>sceUtilityMsgDialog*</c>).
    /// </remarks>
    [PspLibrary("sceUtility", Flags = 0x4001)]
    public static unsafe partial class SceUtility
    {
        #region Public Methods

        /// <summary>
        /// Returns the current lifecycle state of the active message dialog.
        /// </summary>
        /// <returns>
        /// A <see cref="PspUtilityDialogState"/> value encoded as <see cref="int"/>.
        /// </returns>
        /// <remarks>
        /// NID <c>0x9A1C91D7</c>.
        /// </remarks>
        [PspImport(Nid = 0x9A1C91D7u)]
        public static partial int sceUtilityMsgDialogGetStatus();

        /// <summary>
        /// Starts a PSP system message dialog using the specified configuration parameters.
        /// </summary>
        /// <param name="paramsPtr">Pointer to an initialized <see cref="PspUtilityMsgDialogParams"/> struct.</param>
        /// <returns>
        /// <c>0</c> on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0x2AD8E239</c>.
        /// </remarks>
        [PspImport(Nid = 0x2AD8E239u)]
        public static partial int sceUtilityMsgDialogInitStart(PspUtilityMsgDialogParams* paramsPtr);

        /// <summary>
        /// Begins shutting down an active PSP message dialog.
        /// </summary>
        /// <returns>
        /// <c>0</c> on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0x67AF3428</c>.
        /// </remarks>
        [PspImport(Nid = 0x67AF3428u)]
        public static partial int sceUtilityMsgDialogShutdownStart();

        /// <summary>
        /// Advances rendering and input handling for the active PSP message dialog.
        /// </summary>
        /// <param name="n">Animation step value (typically <c>1</c>).</param>
        /// <remarks>
        /// NID <c>0x95FC253B</c>.
        /// </remarks>
        [PspImport(Nid = 0x95FC253Bu)]
        public static partial void sceUtilityMsgDialogUpdate(int n);

        #endregion
    }
}
