using System.Runtime.InteropServices;

namespace ZeroPsp.Sys
{
    /// <summary>
    /// Parameter structure passed to <c>SceUtility.sceUtilityMsgDialogInitStart</c>.
    /// </summary>
    /// <remarks>
    /// Matches the native 580-byte <c>pspUtilityMsgDialogParams</c> layout.
    /// </remarks>
    [StructLayout(LayoutKind.Sequential)]
    public unsafe struct PspUtilityMsgDialogParams
    {
        #region Fields

        /// <summary>
        /// Common utility dialog header.
        /// </summary>
        public PspUtilityDialogCommon Base;

        /// <summary>
        /// Reserved field (set to zero).
        /// </summary>
        public int Unknown;

        /// <summary>
        /// Message dialog mode (<c>0</c> = error code, <c>1</c> = text message).
        /// </summary>
        public int Mode;

        /// <summary>
        /// PSP error code displayed when <see cref="Mode"/> is <c>0</c>.
        /// </summary>
        public uint ErrorValue;

        /// <summary>
        /// Null-terminated UTF-8 message buffer.
        /// </summary>
        public fixed byte Message[512];

        /// <summary>
        /// Dialog option flags (for example, Yes/No buttons or default cursor).
        /// </summary>
        public int Options;

        /// <summary>
        /// Result button selected by the user.
        /// </summary>
        public int ButtonPressed;

        #endregion
    }
}
