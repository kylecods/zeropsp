namespace ZeroPsp.Sys.Memory
{
    /// <summary>
    /// Identifies PSP kernel memory partitions accepted by <c>SysMemUserForUser.sceKernelAllocPartitionMemory</c>.
    /// </summary>
    /// <remarks>
    /// User-mode homebrew applications allocate main RAM blocks from <see cref="User"/> (<c>2</c>).
    /// </remarks>
    public enum PspMemoryPartition : int
    {
        /// <summary>
        /// Kernel partition (<c>1</c>).
        /// </summary>
        Kernel = 1,

        /// <summary>
        /// Main user partition (<c>2</c>, 24 MiB on PSP-1000 / up to 56 MiB on PSP-2000+ with large memory).
        /// </summary>
        User = 2,

        /// <summary>
        /// Kernel mirror partition (<c>3</c>).
        /// </summary>
        KernelMirror = 3,

        /// <summary>
        /// Volatile memory partition (<c>5</c>, 4 MiB extra memory on Slim models when unlocked).
        /// </summary>
        Volatile = 5
    }
}
