namespace ZeroPsp.Sys.Memory
{
    /// <summary>
    /// Specifies allocation placement strategies for <c>SysMemUserForUser.sceKernelAllocPartitionMemory</c>.
    /// </summary>
    /// <remarks>
    /// Values correspond to <c>PSP_SMEM_Low</c>, <c>PSP_SMEM_High</c>, <c>PSP_SMEM_Addr</c>, <c>PSP_SMEM_LowAligned</c>, and <c>PSP_SMEM_HighAligned</c>.
    /// </remarks>
    public enum PspMemoryBlockType : int
    {
        /// <summary>
        /// Allocate from the lowest available address.
        /// </summary>
        Low = 0,

        /// <summary>
        /// Allocate from the highest available address.
        /// </summary>
        High = 1,

        /// <summary>
        /// Allocate at the explicit fixed address specified by the caller.
        /// </summary>
        Address = 2,

        /// <summary>
        /// Allocate low with explicit power-of-two alignment.
        /// </summary>
        LowAligned = 3,

        /// <summary>
        /// Allocate high with explicit power-of-two alignment.
        /// </summary>
        HighAligned = 4
    }
}
