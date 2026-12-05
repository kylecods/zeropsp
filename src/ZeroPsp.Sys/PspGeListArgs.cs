using System.Runtime.InteropServices;

namespace ZeroPsp.Sys
{
    /// <summary>
    /// Display list submission argument structure passed to <c>sceGeListEnQueue</c> and <c>sceGeListEnQueueHead</c>.
    /// </summary>
    /// <remarks>
    /// Matches the native PSP <c>PspGeListArgs</c> structure.
    /// </remarks>
    [StructLayout(LayoutKind.Sequential)]
    public unsafe struct PspGeListArgs
    {
        #region Fields

        /// <summary>
        /// Size of this structure in bytes.
        /// </summary>
        public uint Size;

        /// <summary>
        /// Optional pointer to a saved <c>PspGeContext</c> buffer.
        /// </summary>
        public void* Context;

        /// <summary>
        /// Number of GE call stacks in <see cref="Stacks"/>.
        /// </summary>
        public uint NumStacks;

        /// <summary>
        /// Optional pointer to GE stack storage.
        /// </summary>
        public void* Stacks;

        #endregion
    }
}
