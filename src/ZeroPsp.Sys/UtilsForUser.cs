namespace ZeroPsp.Sys
{
    /// <summary>
    /// Clean-room NID bindings for the PSP <c>UtilsForUser</c> CPU cache maintenance library.
    /// </summary>
    /// <remarks>
    /// Ensures CPU data cache coherency prior to GPU/DMA reads and after DMA writes.
    /// </remarks>
    [PspLibrary("UtilsForUser", Flags = 0x4001)]
    public static unsafe partial class UtilsForUser
    {
        #region Public Methods

        /// <summary>
        /// Invalidates CPU data cache lines covering the specified address range without writing back dirty lines.
        /// </summary>
        /// <param name="addr">Start address of the memory range.</param>
        /// <param name="size">Length of the range in bytes.</param>
        /// <remarks>
        /// NID <c>0xBFA98062</c>.
        /// </remarks>
        [PspImport(Nid = 0xBFA98062u)]
        public static partial void sceKernelDcacheInvalidateRange(void* addr, uint size);

        /// <summary>
        /// Writes back all dirty CPU data cache lines to main memory.
        /// </summary>
        /// <remarks>
        /// NID <c>0x79D1C3FA</c>.
        /// </remarks>
        [PspImport(Nid = 0x79D1C3FAu)]
        public static partial void sceKernelDcacheWritebackAll();

        /// <summary>
        /// Writes back and invalidates all CPU data cache lines.
        /// </summary>
        /// <remarks>
        /// NID <c>0xB435DEC5</c>.
        /// </remarks>
        [PspImport(Nid = 0xB435DEC5u)]
        public static partial void sceKernelDcacheWritebackInvalidateAll();

        /// <summary>
        /// Writes back and invalidates CPU data cache lines covering the specified address range.
        /// </summary>
        /// <param name="addr">Start address of the memory range.</param>
        /// <param name="size">Length of the range in bytes.</param>
        /// <remarks>
        /// NID <c>0x34B9FA9E</c>.
        /// </remarks>
        [PspImport(Nid = 0x34B9FA9Eu)]
        public static partial void sceKernelDcacheWritebackInvalidateRange(void* addr, uint size);

        /// <summary>
        /// Writes back dirty CPU data cache lines covering the specified address range to main memory.
        /// </summary>
        /// <param name="addr">Start address of the memory range.</param>
        /// <param name="size">Length of the range in bytes.</param>
        /// <remarks>
        /// NID <c>0x3EE30821</c>.
        /// </remarks>
        [PspImport(Nid = 0x3EE30821u)]
        public static partial void sceKernelDcacheWritebackRange(void* addr, uint size);

        #endregion
    }
}
