namespace ZeroPsp.Sys
{
    /// <summary>
    /// Specifies the reference origin for <c>sceIoLseek</c> and <c>sceIoLseek32</c>.
    /// </summary>
    /// <remarks>
    /// Values match PSP <c>PSP_SEEK_SET</c>, <c>PSP_SEEK_CUR</c>, and <c>PSP_SEEK_END</c>.
    /// </remarks>
    public enum PspIoWhence : int
    {
        /// <summary>
        /// Seek relative to the start of the file.
        /// </summary>
        Set = 0,

        /// <summary>
        /// Seek relative to the current file position.
        /// </summary>
        Current = 1,

        /// <summary>
        /// Seek relative to the end of the file.
        /// </summary>
        End = 2
    }
}
