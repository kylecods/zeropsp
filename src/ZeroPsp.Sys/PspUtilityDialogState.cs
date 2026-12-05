namespace ZeroPsp.Sys
{
    /// <summary>
    /// Lifecycle states returned by <c>sceUtilityMsgDialogGetStatus</c> and related PSP utility dialogs.
    /// </summary>
    /// <remarks>
    /// Matches the PSP <c>pspUtilityDialogState</c> enumeration.
    /// </remarks>
    public enum PspUtilityDialogState : int
    {
        /// <summary>
        /// No dialog is active.
        /// </summary>
        None = 0,

        /// <summary>
        /// Dialog is initializing.
        /// </summary>
        Init = 1,

        /// <summary>
        /// Dialog is visible and awaiting user interaction.
        /// </summary>
        Visible = 2,

        /// <summary>
        /// Dialog is shutting down.
        /// </summary>
        Quit = 3,

        /// <summary>
        /// Dialog shutdown has completed.
        /// </summary>
        Finished = 4
    }
}
