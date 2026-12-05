using System;

namespace ZeroPsp.Sys.Memory
{
    /// <summary>
    /// Lightweight bump allocator for the PlayStation Portable's 2 MiB embedded video RAM (EDRAM).
    /// </summary>
    /// <remarks>
    /// Tracks both relative EDRAM offsets (used by GE hardware registers) and absolute pointers (used by <c>sceDisplay</c> and CPU copies).
    /// </remarks>
    public sealed unsafe class VramAllocator
    {
        #region Fields

        /// <summary>
        /// Standard PSP EDRAM capacity in bytes (2 MiB).
        /// </summary>
        public const uint EdramSize = 0x00200000u;

        private readonly byte* _basePtr;
        private readonly uint _capacity;
        private uint _offset;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the base EDRAM pointer.
        /// </summary>
        public void* BaseAddress => _basePtr;

        /// <summary>
        /// Gets the total managed VRAM capacity in bytes.
        /// </summary>
        public uint Capacity => _capacity;

        /// <summary>
        /// Gets the remaining free VRAM bytes.
        /// </summary>
        public uint Remaining => _capacity - _offset;

        /// <summary>
        /// Gets the number of allocated VRAM bytes including alignment padding.
        /// </summary>
        public uint Used => _offset;

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a <see cref="VramAllocator"/> over an EDRAM base pointer and capacity.
        /// </summary>
        /// <param name="edramBase">Non-null base pointer to EDRAM.</param>
        /// <param name="totalSize">Managed EDRAM capacity in bytes (defaults to <see cref="EdramSize"/>).</param>
        /// <remarks>
        /// Rejects null base pointers or zero capacity fail-first.
        /// </remarks>
        public VramAllocator(void* edramBase, uint totalSize = EdramSize)
        {
            if (edramBase is null)
            {
                throw new ArgumentNullException(nameof(edramBase), "EDRAM base pointer cannot be null.");
            }

            if (totalSize == 0u)
            {
                throw new ArgumentOutOfRangeException(nameof(totalSize), totalSize, "VRAM capacity must be greater than zero.");
            }

            _basePtr = (byte*)edramBase;
            _capacity = totalSize;
            _offset = 0u;
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Allocates a 64-byte aligned display/draw framebuffer from VRAM.
        /// </summary>
        /// <param name="strideWidth">Buffer stride in pixels (typically <c>512</c>).</param>
        /// <param name="height">Buffer height in pixels (typically <c>272</c>).</param>
        /// <param name="bytesPerPixel">Pixel size in bytes (<c>2</c> for 16-bit or <c>4</c> for 32-bit RGBA8888).</param>
        /// <returns>
        /// A <see cref="VramAllocation"/> aligned to 64 bytes per <c>sceDisplaySetFrameBuf</c> rules.
        /// </returns>
        /// <remarks>
        /// Computes <c>strideWidth * height * bytesPerPixel</c> with overflow checks.
        /// </remarks>
        public VramAllocation AllocateFramebuffer(int strideWidth = 512, int height = 272, int bytesPerPixel = 4)
        {
            if (strideWidth <= 0 || (strideWidth & 63) != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(strideWidth), strideWidth, "Framebuffer stride width must be a positive multiple of 64 pixels.");
            }

            if (height <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(height), height, "Framebuffer height must be positive.");
            }

            if (bytesPerPixel is not (2 or 4))
            {
                throw new ArgumentOutOfRangeException(nameof(bytesPerPixel), bytesPerPixel, "Bytes per pixel must be 2 or 4.");
            }

            uint byteSize = checked((uint)strideWidth * (uint)height * (uint)bytesPerPixel);

            return AllocateStatic(byteSize, alignment: 64u);
        }

        /// <summary>
        /// Allocates an aligned static block from VRAM.
        /// </summary>
        /// <param name="size">Requested byte size (must be greater than zero).</param>
        /// <param name="alignment">Power-of-two byte alignment (default <c>16</c> bytes).</param>
        /// <returns>
        /// A <see cref="VramAllocation"/> describing the relative EDRAM offset and absolute pointer.
        /// </returns>
        /// <example>
        /// <code>
        /// VramAllocation fb = vram.AllocateFramebuffer(512, 272, 4);
        /// </code>
        /// </example>
        /// <remarks>
        /// Throws <see cref="OutOfMemoryException"/> if EDRAM capacity is exceeded.
        /// </remarks>
        public VramAllocation AllocateStatic(uint size, uint alignment = 16u)
        {
            if (!TryAllocateStatic(size, alignment, out VramAllocation allocation))
            {
                throw new OutOfMemoryException($"VRAM out of memory: requested {size} bytes (alignment {alignment}), remaining {Remaining} bytes of {Capacity}.");
            }

            return allocation;
        }

        /// <summary>
        /// Creates a <see cref="VramAllocator"/> backed by hardware EDRAM queried from <c>sceGe_user</c>.
        /// </summary>
        /// <returns>
        /// A <see cref="VramAllocator"/> spanning the hardware EDRAM region.
        /// </returns>
        /// <remarks>
        /// Invokes <see cref="SceGeUser.sceGeEdramGetAddr"/> and <see cref="SceGeUser.sceGeEdramGetSize"/>.
        /// </remarks>
        public static VramAllocator CreateFromHardware()
        {
            void* edramAddr = SceGeUser.sceGeEdramGetAddr();
            uint edramSize = SceGeUser.sceGeEdramGetSize();

            if (edramAddr is null)
            {
                throw new InvalidOperationException("sceGeEdramGetAddr returned a null EDRAM pointer.");
            }

            return new VramAllocator(edramAddr, edramSize == 0u ? EdramSize : edramSize);
        }

        /// <summary>
        /// Resets the VRAM bump cursor back to offset zero.
        /// </summary>
        /// <remarks>
        /// Invalidates previously handed-out static offsets; typically used across scene transitions.
        /// </remarks>
        public void Reset()
        {
            _offset = 0u;
        }

        /// <summary>
        /// Attempts to allocate an aligned static block from VRAM without throwing on insufficient space.
        /// </summary>
        /// <param name="size">Requested byte size (must be greater than zero).</param>
        /// <param name="alignment">Power-of-two byte alignment.</param>
        /// <param name="allocation">When this method returns <see langword="true"/>, receives the allocated VRAM slice.</param>
        /// <returns>
        /// <see langword="true"/> if the allocation succeeded; <see langword="false"/> if remaining VRAM is insufficient.
        /// </returns>
        /// <remarks>
        /// Validates non-zero size and power-of-two alignment fail-first.
        /// </remarks>
        public bool TryAllocateStatic(uint size, uint alignment, out VramAllocation allocation)
        {
            if (size == 0u)
            {
                throw new ArgumentOutOfRangeException(nameof(size), size, "VRAM allocation size must be greater than zero.");
            }

            if (alignment == 0u || (alignment & (alignment - 1u)) != 0u)
            {
                throw new ArgumentOutOfRangeException(nameof(alignment), alignment, "Alignment must be a non-zero power of two.");
            }

            uint mask = alignment - 1u;

            if (_offset > uint.MaxValue - mask)
            {
                allocation = default;

                return false;
            }

            uint alignedOffset = (_offset + mask) & ~mask;

            if (alignedOffset > _capacity || size > (_capacity - alignedOffset))
            {
                allocation = default;

                return false;
            }

            _offset = alignedOffset + size;
            allocation = new VramAllocation(alignedOffset, _basePtr + alignedOffset, size);

            return true;
        }

        #endregion
    }
}
