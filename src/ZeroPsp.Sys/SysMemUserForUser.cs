namespace ZeroPsp.Sys
{
    /// <summary>
    /// Clean-room NID bindings for the PSP <c>SysMemUserForUser</c> kernel memory allocator library.
    /// </summary>
    /// <remarks>
    /// Backs Zero C#'s runtime memory partition allocations on PSP hardware.
    /// </remarks>
    [PspLibrary("SysMemUserForUser", Flags = 0x4000)]
    public static unsafe partial class SysMemUserForUser
    {
        #region Public Methods

        /// <summary>
        /// Allocates a named memory block from a PSP memory partition.
        /// </summary>
        /// <param name="partitionId">Memory partition identifier (for example, <c>2</c> for user main memory).</param>
        /// <param name="name">Null-terminated ASCII block name.</param>
        /// <param name="type">Allocation strategy (<c>0</c> low, <c>1</c> high, <c>2</c> fixed address).</param>
        /// <param name="size">Requested block size in bytes.</param>
        /// <param name="addr">Optional fixed address when <paramref name="type"/> is <c>2</c>; otherwise <see langword="null"/>.</param>
        /// <returns>
        /// A positive block identifier (<c>SceUID</c>) on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0x237DBD4F</c>.
        /// </remarks>
        [PspImport(Nid = 0x237DBD4Fu)]
        public static partial int sceKernelAllocPartitionMemory(int partitionId, byte* name, int type, uint size, void* addr);

        /// <summary>
        /// Frees a previously allocated PSP memory partition block.
        /// </summary>
        /// <param name="blockId">The <c>SceUID</c> returned by <see cref="sceKernelAllocPartitionMemory"/>.</param>
        /// <returns>
        /// <c>0</c> on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0xB6D61D02</c>.
        /// </remarks>
        [PspImport(Nid = 0xB6D61D02u)]
        public static partial int sceKernelFreePartitionMemory(int blockId);

        /// <summary>
        /// Returns the base address of an allocated PSP memory block.
        /// </summary>
        /// <param name="blockId">The <c>SceUID</c> returned by <see cref="sceKernelAllocPartitionMemory"/>.</param>
        /// <returns>
        /// The start pointer of the allocated block, or <see langword="null"/> on failure.
        /// </returns>
        /// <remarks>
        /// NID <c>0x9D9A5BA1</c>.
        /// </remarks>
        [PspImport(Nid = 0x9D9A5BA1u)]
        public static partial void* sceKernelGetBlockHeadAddr(int blockId);

        /// <summary>
        /// Returns the size in bytes of the largest contiguous free block in user memory.
        /// </summary>
        /// <returns>
        /// The maximum contiguous free block size in bytes.
        /// </returns>
        /// <remarks>
        /// NID <c>0xA291F107</c>.
        /// </remarks>
        [PspImport(Nid = 0xA291F107u)]
        public static partial uint sceKernelMaxFreeMemSize();

        /// <summary>
        /// Returns the total free user memory size in bytes across all free blocks.
        /// </summary>
        /// <returns>
        /// The total free memory size in bytes.
        /// </returns>
        /// <remarks>
        /// NID <c>0xF919F628</c>.
        /// </remarks>
        [PspImport(Nid = 0xF919F628u)]
        public static partial uint sceKernelTotalFreeMemSize();

        #endregion
    }
}
