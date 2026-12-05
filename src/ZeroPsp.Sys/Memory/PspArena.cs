using System;

namespace ZeroPsp.Sys.Memory
{
    /// <summary>
    /// Clean-room linear bump/arena allocator backed either by a PSP user memory partition block or a caller-provided native buffer.
    /// </summary>
    /// <remarks>
    /// Designed for Zero C# without managed GC overhead or reflection.
    /// </remarks>
    public sealed unsafe class PspArena : IDisposable
    {
        #region Fields

        private readonly byte* _basePtr;
        private readonly int _blockId;
        private readonly nuint _capacity;
        private bool _disposed;
        private nuint _offset;
        private readonly bool _ownsMemory;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the base native pointer of the arena backing memory.
        /// </summary>
        public void* BaseAddress => _basePtr;

        /// <summary>
        /// Gets the total capacity of the arena in bytes.
        /// </summary>
        public nuint Capacity => _capacity;

        /// <summary>
        /// Gets the remaining unallocated byte capacity.
        /// </summary>
        public nuint Remaining => _capacity - _offset;

        /// <summary>
        /// Gets the number of bytes currently consumed by allocations and alignment padding.
        /// </summary>
        public nuint Used => _offset;

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a <see cref="PspArena"/> over a caller-owned native memory buffer.
        /// </summary>
        /// <param name="buffer">Non-null pointer to the backing buffer.</param>
        /// <param name="capacity">Total capacity of <paramref name="buffer"/> in bytes.</param>
        /// <remarks>
        /// Disposing an arena created with this constructor marks it disposed without freeing <paramref name="buffer"/>.
        /// </remarks>
        public PspArena(byte* buffer, nuint capacity)
            : this(buffer, capacity, blockId: -1, ownsMemory: false)
        {
        }

        private PspArena(byte* buffer, nuint capacity, int blockId, bool ownsMemory)
        {
            if (buffer is null)
            {
                throw new ArgumentNullException(nameof(buffer), "Arena backing buffer pointer cannot be null.");
            }

            if (capacity == 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "Arena capacity must be greater than zero.");
            }

            if ((nuint)buffer > nuint.MaxValue - capacity)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "Arena buffer range overflows native address space.");
            }

            _basePtr = buffer;
            _capacity = capacity;
            _blockId = blockId;
            _ownsMemory = ownsMemory;
            _offset = 0;
            _disposed = false;
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Allocates an aligned block of <paramref name="size"/> bytes from the arena.
        /// </summary>
        /// <param name="size">Number of bytes to allocate (must be greater than zero).</param>
        /// <param name="alignment">Power-of-two byte alignment (default <c>16</c> bytes for PSP DMA/VFPU compatibility).</param>
        /// <returns>
        /// A non-null native pointer to the allocated region.
        /// </returns>
        /// <example>
        /// <code>
        /// void* buffer = arena.Allocate(1024, 64);
        /// </code>
        /// </example>
        /// <remarks>
        /// Throws <see cref="OutOfMemoryException"/> if the arena has insufficient remaining capacity.
        /// </remarks>
        public void* Allocate(nuint size, nuint alignment = 16)
        {
            if (!TryAllocate(size, alignment, out void* pointer))
            {
                throw new OutOfMemoryException($"PspArena out of memory: requested {size} bytes (alignment {alignment}), remaining {Remaining} bytes of {Capacity}.");
            }

            return pointer;
        }

        /// <summary>
        /// Allocates an aligned array of <paramref name="count"/> unmanaged <typeparamref name="T"/> elements.
        /// </summary>
        /// <typeparam name="T">Unmanaged element type.</typeparam>
        /// <param name="count">Number of elements to allocate.</param>
        /// <param name="alignment">Power-of-two byte alignment (default <c>16</c>).</param>
        /// <returns>
        /// A typed native pointer to the first element.
        /// </returns>
        /// <remarks>
        /// Checks element-count multiplication for overflow prior to bumping the arena cursor.
        /// </remarks>
        public T* Allocate<T>(int count = 1, nuint alignment = 16) where T : unmanaged
        {
            if (count <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(count), count, "Element count must be greater than zero.");
            }

            nuint elementSize = (nuint)sizeof(T);
            nuint uCount = (nuint)count;

            if (elementSize > nuint.MaxValue / uCount)
            {
                throw new OverflowException("Requested typed arena allocation size overflows native pointer range.");
            }

            return (T*)Allocate(elementSize * uCount, alignment);
        }

        /// <summary>
        /// Allocates a new <see cref="PspArena"/> backed by the PSP user memory partition via <c>sceKernelAllocPartitionMemory</c>.
        /// </summary>
        /// <param name="size">Requested block size in bytes (must fit in 32-bit PSP user space).</param>
        /// <param name="name">Optional kernel memory block name (truncated to 31 ASCII characters).</param>
        /// <returns>
        /// An owned <see cref="PspArena"/> instance that frees the partition block on <see cref="Dispose"/>.
        /// </returns>
        /// <remarks>
        /// Calls <see cref="SysMemUserForUser.sceKernelAllocPartitionMemory"/> and <see cref="SysMemUserForUser.sceKernelGetBlockHeadAddr"/>.
        /// </remarks>
        public static PspArena CreateFromUserPartition(uint size, string name = "ZeroPspArena")
        {
            if (size == 0u)
            {
                throw new ArgumentOutOfRangeException(nameof(size), size, "Partition arena size must be greater than zero.");
            }

            ArgumentException.ThrowIfNullOrWhiteSpace(name);

            byte* nameBuf = stackalloc byte[32];
            int copyLen = Math.Min(name.Length, 31);

            for (int i = 0; i < copyLen; i++)
            {
                char ch = name[i];
                nameBuf[i] = ch <= 0x7F ? (byte)ch : (byte)'_';
            }

            nameBuf[copyLen] = 0;

            int blockId = SysMemUserForUser.sceKernelAllocPartitionMemory(
                (int)PspMemoryPartition.User,
                nameBuf,
                (int)PspMemoryBlockType.Low,
                size,
                null);

            if (blockId < 0)
            {
                throw new OutOfMemoryException($"sceKernelAllocPartitionMemory failed with PSP error 0x{blockId:X8} for {size} bytes.");
            }

            void* headAddr = SysMemUserForUser.sceKernelGetBlockHeadAddr(blockId);

            if (headAddr is null)
            {
                _ = SysMemUserForUser.sceKernelFreePartitionMemory(blockId);

                throw new InvalidOperationException($"sceKernelGetBlockHeadAddr returned null for block ID {blockId}.");
            }

            return new PspArena((byte*)headAddr, size, blockId, ownsMemory: true);
        }

        /// <summary>
        /// Releases kernel partition memory if this arena owns a PSP memory block.
        /// </summary>
        /// <remarks>
        /// Safe to call multiple times; subsequent allocation calls throw <see cref="ObjectDisposedException"/>.
        /// </remarks>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _offset = 0;

            if (_ownsMemory && _blockId >= 0)
            {
                _ = SysMemUserForUser.sceKernelFreePartitionMemory(_blockId);
            }
        }

        /// <summary>
        /// Resets the bump cursor to the start of the arena, optionally clearing previously used bytes.
        /// </summary>
        /// <param name="zeroMemory">If <see langword="true"/>, zeroes all bytes up to the previous high-water mark.</param>
        /// <remarks>
        /// Throws <see cref="ObjectDisposedException"/> if the arena has already been disposed.
        /// </remarks>
        public void Reset(bool zeroMemory = false)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            if (zeroMemory && _offset > 0)
            {
                for (nuint i = 0; i < _offset; i++)
                {
                    _basePtr[i] = 0;
                }
            }

            _offset = 0;
        }

        /// <summary>
        /// Attempts to allocate an aligned block of <paramref name="size"/> bytes without throwing on insufficient space.
        /// </summary>
        /// <param name="size">Number of bytes to allocate (must be greater than zero).</param>
        /// <param name="alignment">Power-of-two byte alignment.</param>
        /// <param name="pointer">When this method returns <see langword="true"/>, receives the allocated pointer; otherwise <see langword="null"/>.</param>
        /// <returns>
        /// <see langword="true"/> if the allocation succeeded; <see langword="false"/> if remaining capacity is insufficient.
        /// </returns>
        /// <remarks>
        /// Still validates disposal state, non-zero size, and power-of-two alignment fail-first.
        /// </remarks>
        public bool TryAllocate(nuint size, nuint alignment, out void* pointer)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            if (size == 0)
            {
                throw new ArgumentOutOfRangeException(nameof(size), size, "Allocation size must be greater than zero.");
            }

            if (alignment == 0 || (alignment & (alignment - 1)) != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(alignment), alignment, "Alignment must be a non-zero power of two.");
            }

            nuint currentAddr = (nuint)_basePtr + _offset;
            nuint mask = alignment - 1;

            if (currentAddr > nuint.MaxValue - mask)
            {
                pointer = null;

                return false;
            }

            nuint alignedAddr = (currentAddr + mask) & ~mask;
            nuint padding = alignedAddr - currentAddr;
            nuint remaining = _capacity - _offset;

            if (padding > remaining || size > (remaining - padding))
            {
                pointer = null;

                return false;
            }

            _offset += padding + size;
            pointer = (void*)alignedAddr;

            return true;
        }

        #endregion
    }
}
