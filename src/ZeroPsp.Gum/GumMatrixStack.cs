using System;

using ZeroPsp.Gu;

namespace ZeroPsp.Gum
{
    /// <summary>
    /// 32-deep single-precision matrix stack matching the PSP <c>libpspgum</c> transformation pipeline.
    /// </summary>
    /// <remarks>
    /// Validates stack overflow (<c>32</c> matrices max) and underflow fail-first.
    /// </remarks>
    public sealed class GumMatrixStack
    {
        #region Fields

        /// <summary>
        /// Maximum matrix stack depth supported by PSP GUM (<c>32</c>).
        /// </summary>
        public const int MaxDepth = 32;

        private readonly PspMatrix4x4[] _stack = new PspMatrix4x4[MaxDepth];
        private int _top;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the matrix currently at the top of the stack.
        /// </summary>
        public ref readonly PspMatrix4x4 CurrentMatrix => ref _stack[_top];

        /// <summary>
        /// Gets the active stack depth (<c>1..32</c>).
        /// </summary>
        public int Depth => _top + 1;

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new <see cref="GumMatrixStack"/> with an identity matrix at depth <c>1</c>.
        /// </summary>
        /// <remarks>
        /// Allocates a fixed 32-entry array upfront so push/pop operations allocate zero heap memory.
        /// </remarks>
        public GumMatrixStack()
        {
            _stack[0] = PspMatrix4x4.Identity;
            _top = 0;
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Replaces the top matrix with the 4x4 identity matrix.
        /// </summary>
        /// <remarks>
        /// Does not alter the current stack depth.
        /// </remarks>
        public void LoadIdentity()
        {
            _stack[_top] = PspMatrix4x4.Identity;
        }

        /// <summary>
        /// Replaces the top matrix with <paramref name="matrix"/>.
        /// </summary>
        /// <param name="matrix">The matrix to load.</param>
        /// <remarks>
        /// Does not alter the current stack depth.
        /// </remarks>
        public void LoadMatrix(in PspMatrix4x4 matrix)
        {
            _stack[_top] = matrix;
        }

        /// <summary>
        /// Post-multiplies the current matrix by a right-handed look-at view matrix.
        /// </summary>
        /// <param name="eye">Camera position.</param>
        /// <param name="target">Look target point.</param>
        /// <param name="up">Up direction vector.</param>
        /// <remarks>
        /// Equivalent to <c>MultMatrix(PspMatrix4x4.CreateLookAt(eye, target, up))</c>.
        /// </remarks>
        public void LookAt(PspVector3 eye, PspVector3 target, PspVector3 up)
        {
            PspMatrix4x4 view = PspMatrix4x4.CreateLookAt(eye, target, up);
            MultMatrix(in view);
        }

        /// <summary>
        /// Post-multiplies the top matrix by <paramref name="matrix"/> (<c>Current = Current * matrix</c>).
        /// </summary>
        /// <param name="matrix">Right-hand multiplier matrix.</param>
        /// <remarks>
        /// Follows column-major OpenGL / PSP GUM post-multiplication semantics.
        /// </remarks>
        public void MultMatrix(in PspMatrix4x4 matrix)
        {
            _stack[_top] = PspMatrix4x4.Multiply(in _stack[_top], in matrix);
        }

        /// <summary>
        /// Post-multiplies the current matrix by an orthographic projection matrix.
        /// </summary>
        /// <param name="left">Left clipping plane.</param>
        /// <param name="right">Right clipping plane.</param>
        /// <param name="bottom">Bottom clipping plane.</param>
        /// <param name="top">Top clipping plane.</param>
        /// <param name="near">Near clipping plane.</param>
        /// <param name="far">Far clipping plane.</param>
        /// <remarks>
        /// Equivalent to <c>MultMatrix(PspMatrix4x4.CreateOrthographic(...))</c>.
        /// </remarks>
        public void Ortho(float left, float right, float bottom, float top, float near, float far)
        {
            PspMatrix4x4 ortho = PspMatrix4x4.CreateOrthographic(left, right, bottom, top, near, far);
            MultMatrix(in ortho);
        }

        /// <summary>
        /// Post-multiplies the current matrix by a perspective projection matrix.
        /// </summary>
        /// <param name="fovyRadians">Vertical field of view in radians.</param>
        /// <param name="aspect">Viewport aspect ratio (<c>width / height</c>).</param>
        /// <param name="near">Near clipping plane.</param>
        /// <param name="far">Far clipping plane.</param>
        /// <remarks>
        /// Equivalent to <c>MultMatrix(PspMatrix4x4.CreatePerspectiveFieldOfView(...))</c>.
        /// </remarks>
        public void Perspective(float fovyRadians, float aspect, float near, float far)
        {
            PspMatrix4x4 proj = PspMatrix4x4.CreatePerspectiveFieldOfView(fovyRadians, aspect, near, far);
            MultMatrix(in proj);
        }

        /// <summary>
        /// Pops the top matrix off the stack, restoring the previously pushed matrix.
        /// </summary>
        /// <remarks>
        /// Throws <see cref="InvalidOperationException"/> if the stack is already at base depth <c>1</c>.
        /// </remarks>
        public void PopMatrix()
        {
            if (_top == 0)
            {
                throw new InvalidOperationException("GumMatrixStack underflow: cannot pop the base matrix.");
            }

            _top--;
        }

        /// <summary>
        /// Duplicates the top matrix onto the next stack slot.
        /// </summary>
        /// <remarks>
        /// Throws <see cref="InvalidOperationException"/> if the stack depth is already <see cref="MaxDepth"/> (<c>32</c>).
        /// </remarks>
        public void PushMatrix()
        {
            if (_top >= MaxDepth - 1)
            {
                throw new InvalidOperationException($"GumMatrixStack overflow: maximum depth of {MaxDepth} exceeded.");
            }

            _stack[_top + 1] = _stack[_top];
            _top++;
        }

        /// <summary>
        /// Post-multiplies the current matrix by an X-axis rotation.
        /// </summary>
        /// <param name="radians">Angle in radians.</param>
        /// <remarks>
        /// Equivalent to <c>MultMatrix(PspMatrix4x4.CreateRotationX(radians))</c>.
        /// </remarks>
        public void RotateX(float radians)
        {
            PspMatrix4x4 rot = PspMatrix4x4.CreateRotationX(radians);
            MultMatrix(in rot);
        }

        /// <summary>
        /// Post-multiplies the current matrix by a Y-axis rotation.
        /// </summary>
        /// <param name="radians">Angle in radians.</param>
        /// <remarks>
        /// Equivalent to <c>MultMatrix(PspMatrix4x4.CreateRotationY(radians))</c>.
        /// </remarks>
        public void RotateY(float radians)
        {
            PspMatrix4x4 rot = PspMatrix4x4.CreateRotationY(radians);
            MultMatrix(in rot);
        }

        /// <summary>
        /// Post-multiplies the current matrix by a Z-axis rotation.
        /// </summary>
        /// <param name="radians">Angle in radians.</param>
        /// <remarks>
        /// Equivalent to <c>MultMatrix(PspMatrix4x4.CreateRotationZ(radians))</c>.
        /// </remarks>
        public void RotateZ(float radians)
        {
            PspMatrix4x4 rot = PspMatrix4x4.CreateRotationZ(radians);
            MultMatrix(in rot);
        }

        /// <summary>
        /// Post-multiplies the current matrix by a scale transform.
        /// </summary>
        /// <param name="x">X scale.</param>
        /// <param name="y">Y scale.</param>
        /// <param name="z">Z scale.</param>
        /// <remarks>
        /// Equivalent to <c>MultMatrix(PspMatrix4x4.CreateScale(x, y, z))</c>.
        /// </remarks>
        public void Scale(float x, float y, float z)
        {
            PspMatrix4x4 scale = PspMatrix4x4.CreateScale(x, y, z);
            MultMatrix(in scale);
        }

        /// <summary>
        /// Post-multiplies the current matrix by a vector scale transform.
        /// </summary>
        /// <param name="scale">Scale vector.</param>
        /// <remarks>
        /// Equivalent to <c>Scale(scale.X, scale.Y, scale.Z)</c>.
        /// </remarks>
        public void Scale(PspVector3 scale)
        {
            Scale(scale.X, scale.Y, scale.Z);
        }

        /// <summary>
        /// Post-multiplies the current matrix by a 3D translation transform.
        /// </summary>
        /// <param name="x">X offset.</param>
        /// <param name="y">Y offset.</param>
        /// <param name="z">Z offset.</param>
        /// <remarks>
        /// Equivalent to <c>MultMatrix(PspMatrix4x4.CreateTranslation(x, y, z))</c>.
        /// </remarks>
        public void Translate(float x, float y, float z)
        {
            PspMatrix4x4 trans = PspMatrix4x4.CreateTranslation(x, y, z);
            MultMatrix(in trans);
        }

        /// <summary>
        /// Post-multiplies the current matrix by a vector translation transform.
        /// </summary>
        /// <param name="translation">Translation vector.</param>
        /// <remarks>
        /// Equivalent to <c>Translate(translation.X, translation.Y, translation.Z)</c>.
        /// </remarks>
        public void Translate(PspVector3 translation)
        {
            Translate(translation.X, translation.Y, translation.Z);
        }

        /// <summary>
        /// Uploads the current top matrix into the GE display list via <see cref="GuContext.SetMatrix"/>.
        /// </summary>
        /// <param name="gu">Active <see cref="GuContext"/> display list builder.</param>
        /// <param name="mode">Target GE matrix register bank.</param>
        /// <remarks>
        /// Uses a stack-allocated 16-float span with zero heap allocation.
        /// </remarks>
        public void UploadTo(GuContext gu, GuMatrixMode mode)
        {
            ArgumentNullException.ThrowIfNull(gu);

            Span<float> elements = stackalloc float[16];
            _stack[_top].CopyTo(elements);
            gu.SetMatrix(mode, elements);
        }

        #endregion
    }
}
