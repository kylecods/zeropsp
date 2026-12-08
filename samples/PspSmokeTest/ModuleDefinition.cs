using ZeroPsp.Sys;

[assembly: PspModule("PspSmokeTest", Attributes = 0, Major = 1, Minor = 0)]

namespace PspSmokeTest
{
    /// <summary>
    /// Marker type for the standalone ZeroPsp.Sdk native PRX/NID smoke-test sample.
    /// </summary>
    /// <remarks>
    /// The <see cref="PspModuleAttribute"/> on this assembly instructs <c>ZeroPsp.Generators</c> to emit
    /// <c>psp_module_info.s</c> and <c>psp_stubs.s</c>, which are linked with <c>crt0.s</c> and <c>smoke_main.c</c>
    /// to verify end-to-end EBOOT.PBP execution in PPSSPP without requiring an external Zero C# bitcode emitter.
    /// </remarks>
    public static class SmokeModule
    {
    }
}
