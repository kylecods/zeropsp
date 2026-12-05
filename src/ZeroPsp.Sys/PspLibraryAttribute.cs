using System;

namespace ZeroPsp.Sys
{
    /// <summary>
    /// Marks a partial static or non-generic class as a Sony PSP PRX import library stub group.
    /// </summary>
    /// <example>
    /// <code>
    /// [PspLibrary("sceDisplay", Flags = 0x4001)]
    /// public static partial class SceDisplay
    /// {
    ///     [PspImport(Nid = 0x984C27E7)]
    ///     public static partial int sceDisplayWaitVblankStart();
    /// }
    /// </code>
    /// </example>
    /// <remarks>
    /// Consumed by <c>ZeroPsp.Generators</c> to emit <c>[DllImport("*")]</c> bindings and <c>.lib.stub</c> MIPS32 assembly entries.
    /// </remarks>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
    public sealed class PspLibraryAttribute : Attribute
    {
        #region Fields

        private readonly string _name;

        #endregion

        #region Properties

        /// <summary>
        /// Gets or sets the PSP library import flags (default <c>0x4001</c> for late-binding user imports).
        /// </summary>
        public ushort Flags { get; set; } = 0x4001;

        /// <summary>
        /// Gets the PSP firmware library name (for example, <c>"sceDisplay"</c> or <c>"ThreadManForUser"</c>).
        /// </summary>
        public string Name => _name;

        /// <summary>
        /// Gets or sets the imported library version field in <c>SceLibraryStubTable</c>.
        /// </summary>
        public ushort Version { get; set; }

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new <see cref="PspLibraryAttribute"/> targeting the specified PSP library name.
        /// </summary>
        /// <param name="name">The exact PSP firmware library name.</param>
        /// <remarks>
        /// Invalid library names produce diagnostic <c>ZPSP002</c>.
        /// </remarks>
        public PspLibraryAttribute(string name)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);

            _name = name;
        }

        #endregion
    }
}
