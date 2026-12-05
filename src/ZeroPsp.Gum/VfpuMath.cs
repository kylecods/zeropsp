using System.Runtime.InteropServices;

namespace ZeroPsp.Gum
{
    /// <summary>
    /// Native Allegrex VFPU hardware math bindings backed by <c>vfpu_math.s</c>.
    /// </summary>
    /// <remarks>
    /// Links cleanly via <c>[DllImport("*")]</c> against <c>vfpu_math.o</c> in PSP native builds; unused functions are stripped by <c>ld.lld --gc-sections</c>.
    /// </remarks>
    public static unsafe class VfpuMath
    {
        #region Public Methods

        /// <summary>
        /// Computes <c>cos(radians)</c> using the Allegrex VFPU <c>vcos.s</c> instruction.
        /// </summary>
        /// <param name="radians">Angle in radians.</param>
        /// <returns>
        /// Cosine of <paramref name="radians"/>.
        /// </returns>
        /// <remarks>
        /// Scales radians by <c>2 / pi</c> prior to <c>vcos.s</c>.
        /// </remarks>
        [DllImport("*", EntryPoint = "vfpu_cosf")]
        public static extern float Cos(float radians);

        /// <summary>
        /// Multiplies two 16-byte aligned column-major 4x4 matrices (<c>dst = a * b</c>) on the VFPU.
        /// </summary>
        /// <param name="dst">16-byte aligned destination 4x4 matrix pointer (64 bytes).</param>
        /// <param name="a">16-byte aligned left 4x4 matrix pointer (64 bytes).</param>
        /// <param name="b">16-byte aligned right 4x4 matrix pointer (64 bytes).</param>
        /// <remarks>
        /// Uses <c>lv.q</c>, <c>vmmul.q</c>, and <c>sv.q</c>; pointers must be 16-byte aligned.
        /// </remarks>
        [DllImport("*", EntryPoint = "vfpu_mat4_mul")]
        public static extern void MultiplyMatrix4x4(float* dst, float* a, float* b);

        /// <summary>
        /// Normalizes a 3-component float vector (<c>dst = normalize(src)</c>) on the VFPU.
        /// </summary>
        /// <param name="dst">Destination 3-float vector pointer.</param>
        /// <param name="src">Source 3-float vector pointer.</param>
        /// <remarks>
        /// Uses <c>vdot.t</c>, <c>vrsq.s</c>, and <c>vscl.t</c>.
        /// </remarks>
        [DllImport("*", EntryPoint = "vfpu_vec3_normalize")]
        public static extern void NormalizeVector3(float* dst, float* src);

        /// <summary>
        /// Computes <c>sin(radians)</c> using the Allegrex VFPU <c>vsin.s</c> instruction.
        /// </summary>
        /// <param name="radians">Angle in radians.</param>
        /// <returns>
        /// Sine of <paramref name="radians"/>.
        /// </returns>
        /// <remarks>
        /// Scales radians by <c>2 / pi</c> prior to <c>vsin.s</c>.
        /// </remarks>
        [DllImport("*", EntryPoint = "vfpu_sinf")]
        public static extern float Sin(float radians);

        #endregion
    }
}
