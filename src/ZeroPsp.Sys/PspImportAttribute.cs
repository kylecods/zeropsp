using System;

namespace ZeroPsp.Sys
{
    /// <summary>
    /// Associates a <see langword="static"/> <see langword="partial"/> or <see langword="extern"/> method with a Sony PSP Name Identifier (NID).
    /// </summary>
    /// <example>
    /// <code>
    /// [PspImport(Nid = 0x984C27E7)]
    /// public static partial int sceDisplayWaitVblankStart();
    /// </code>
    /// </example>
    /// <remarks>
    /// The containing class must be annotated with <see cref="PspLibraryAttribute"/> and declared <see langword="partial"/>.
    /// </remarks>
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
    public sealed class PspImportAttribute : Attribute
    {
        #region Properties

        /// <summary>
        /// Gets or sets an optional native stub symbol name; defaults to the C# method name when omitted.
        /// </summary>
        public string? EntryPoint { get; set; }

        /// <summary>
        /// Gets or sets the 32-bit PSP NID (first 4 little-endian bytes of the SHA-1 digest of the native function name).
        /// </summary>
        public uint Nid { get; set; }

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new <see cref="PspImportAttribute"/> using named property initialization.
        /// </summary>
        /// <remarks>
        /// Specify <see cref="Nid"/> via object initializer syntax such as <c>[PspImport(Nid = 0x984C27E7)]</c>.
        /// </remarks>
        public PspImportAttribute()
        {
        }

        /// <summary>
        /// Initializes a new <see cref="PspImportAttribute"/> with a positional 32-bit NID.
        /// </summary>
        /// <param name="nid">The 32-bit PSP Name Identifier.</param>
        /// <remarks>
        /// Equivalent to setting <see cref="Nid"/> via named property syntax.
        /// </remarks>
        public PspImportAttribute(uint nid)
        {
            Nid = nid;
        }

        #endregion
    }
}
