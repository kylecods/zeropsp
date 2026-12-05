using System;

namespace ZeroPsp.Sys.Memory
{
    /// <summary>
    /// Describes an allocated region inside PSP embedded video RAM (EDRAM).
    /// </summary>
    /// <remarks>
    /// Returned by <see cref="VramAllocator"/> methods.
    /// </remarks>
    public readonly unsafe struct VramAllocation : IEquatable<VramAllocation>
    {
        #region Fields

        private readonly uint _offset;
        private readonly void* _pointer;
        private readonly uint _size;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the relative byte offset from the EDRAM base address (for GE display list commands).
        /// </summary>
        public uint Offset => _offset;

        /// <summary>
        /// Gets the absolute CPU/EDRAM pointer (for <c>sceDisplaySetFrameBuf</c> or direct pixel writes).
        /// </summary>
        public void* Pointer => _pointer;

        /// <summary>
        /// Gets the allocated size in bytes.
        /// </summary>
        public uint Size => _size;

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a <see cref="VramAllocation"/> descriptor.
        /// </summary>
        /// <param name="offset">Relative byte offset from EDRAM base.</param>
        /// <param name="pointer">Absolute EDRAM pointer.</param>
        /// <param name="size">Allocated size in bytes.</param>
        /// <remarks>
        /// Typically constructed by <see cref="VramAllocator.AllocateStatic"/>.
        /// </remarks>
        public VramAllocation(uint offset, void* pointer, uint size)
        {
            _offset = offset;
            _pointer = pointer;
            _size = size;
        }

        #endregion

        #region Public Methods

        /// <inheritdoc/>
        public bool Equals(VramAllocation other)
        {
            return _offset == other._offset &&
                _pointer == other._pointer &&
                _size == other._size;
        }

        /// <inheritdoc/>
        public override bool Equals(object? obj)
        {
            return obj is VramAllocation other && Equals(other);
        }

        /// <inheritdoc/>
        public override int GetHashCode()
        {
            return HashCode.Combine(_offset, (nuint)_pointer, _size);
        }

        #endregion
    }
}
