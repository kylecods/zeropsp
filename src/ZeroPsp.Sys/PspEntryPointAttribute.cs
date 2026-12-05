using System;

namespace ZeroPsp.Sys
{
    /// <summary>
    /// Marks a concrete <c>PspApp</c> subclass as the ZeroPsp application entry point so <c>ZeroPsp.Generators</c> emits the managed <c>Main</c> and native <c>Program_Main</c> bootstrap stubs.
    /// </summary>
    /// <example>
    /// <code>
    /// [PspEntryPoint]
    /// public sealed class MyGame : PspApp
    /// {
    ///     protected override void OnFrame(PspFrameContext frame)
    ///     {
    ///     }
    /// }
    /// </code>
    /// </example>
    /// <remarks>
    /// Applied to a top-level, non-abstract, non-generic <see langword="public"/> class deriving from <c>ZeroPsp.Core.PspApp</c> with a public parameterless constructor.
    /// </remarks>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
    public sealed class PspEntryPointAttribute : Attribute
    {
    }
}
