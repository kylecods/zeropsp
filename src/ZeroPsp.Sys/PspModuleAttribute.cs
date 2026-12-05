using System;

namespace ZeroPsp.Sys
{
    /// <summary>
    /// Declares Sony PSP module metadata (<c>.rodata.sceModuleInfo</c>) for the compiled assembly.
    /// </summary>
    /// <example>
    /// <code>
    /// [assembly: PspModule("HelloZeroPsp", Attributes = 0x0000, Major = 1, Minor = 0)]
    /// </code>
    /// </example>
    /// <remarks>
    /// Consumed at compile time by <c>ZeroPsp.Generators</c> to emit <c>psp_module_info.s</c>.
    /// </remarks>
    [AttributeUsage(AttributeTargets.Assembly, AllowMultiple = false)]
    public sealed class PspModuleAttribute : Attribute
    {
        #region Fields

        private readonly string _name;

        #endregion

        #region Properties

        /// <summary>
        /// Gets or sets the PSP module attribute flags (for example, <c>0x0000</c> for user mode or <c>0x1000</c> for kernel mode).
        /// </summary>
        public ushort Attributes { get; set; }

        /// <summary>
        /// Gets or sets the module major version number.
        /// </summary>
        public byte Major { get; set; } = 1;

        /// <summary>
        /// Gets or sets the module minor version number.
        /// </summary>
        public byte Minor { get; set; }

        /// <summary>
        /// Gets the PSP module name (maximum 27 ASCII bytes plus null terminator).
        /// </summary>
        public string Name => _name;

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new <see cref="PspModuleAttribute"/> with the given module name.
        /// </summary>
        /// <param name="name">The PSP module name (non-whitespace ASCII, max 27 bytes).</param>
        /// <remarks>
        /// Names longer than 27 bytes or containing non-ASCII characters produce diagnostic <c>ZPSP001</c>.
        /// </remarks>
        public PspModuleAttribute(string name)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);

            _name = name;
        }

        #endregion
    }
}
