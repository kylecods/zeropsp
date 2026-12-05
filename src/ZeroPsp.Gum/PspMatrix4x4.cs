using System;
using System.Runtime.InteropServices;

namespace ZeroPsp.Gum
{
    /// <summary>
    /// Column-major single-precision 4x4 transformation matrix matching the PlayStation Portable GE and VFPU matrix layout.
    /// </summary>
    /// <remarks>
    /// Columns are stored contiguously in memory: column 0 (<c>M00..M30</c>), column 1 (<c>M01..M31</c>),
    /// column 2 (<c>M02..M32</c>), and column 3 (<c>M03..M33</c>, translation in <c>M03..M23</c>).
    /// </remarks>
    [StructLayout(LayoutKind.Sequential)]
    public readonly struct PspMatrix4x4 : IEquatable<PspMatrix4x4>
    {
        #region Fields

        /// <summary>
        /// Row 0, Column 0.
        /// </summary>
        public readonly float M00;

        /// <summary>
        /// Row 1, Column 0.
        /// </summary>
        public readonly float M10;

        /// <summary>
        /// Row 2, Column 0.
        /// </summary>
        public readonly float M20;

        /// <summary>
        /// Row 3, Column 0.
        /// </summary>
        public readonly float M30;

        /// <summary>
        /// Row 0, Column 1.
        /// </summary>
        public readonly float M01;

        /// <summary>
        /// Row 1, Column 1.
        /// </summary>
        public readonly float M11;

        /// <summary>
        /// Row 2, Column 1.
        /// </summary>
        public readonly float M21;

        /// <summary>
        /// Row 3, Column 1.
        /// </summary>
        public readonly float M31;

        /// <summary>
        /// Row 0, Column 2.
        /// </summary>
        public readonly float M02;

        /// <summary>
        /// Row 1, Column 2.
        /// </summary>
        public readonly float M12;

        /// <summary>
        /// Row 2, Column 2.
        /// </summary>
        public readonly float M22;

        /// <summary>
        /// Row 3, Column 2.
        /// </summary>
        public readonly float M32;

        /// <summary>
        /// Row 0, Column 3 (X translation).
        /// </summary>
        public readonly float M03;

        /// <summary>
        /// Row 1, Column 3 (Y translation).
        /// </summary>
        public readonly float M13;

        /// <summary>
        /// Row 2, Column 3 (Z translation).
        /// </summary>
        public readonly float M23;

        /// <summary>
        /// Row 3, Column 3.
        /// </summary>
        public readonly float M33;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the 4x4 multiplicative identity matrix.
        /// </summary>
        public static PspMatrix4x4 Identity => new(
            1.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 1.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 1.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 1.0f);

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a <see cref="PspMatrix4x4"/> from 16 column-major elements.
        /// </summary>
        /// <param name="m00">Row 0, Column 0.</param>
        /// <param name="m10">Row 1, Column 0.</param>
        /// <param name="m20">Row 2, Column 0.</param>
        /// <param name="m30">Row 3, Column 0.</param>
        /// <param name="m01">Row 0, Column 1.</param>
        /// <param name="m11">Row 1, Column 1.</param>
        /// <param name="m21">Row 2, Column 1.</param>
        /// <param name="m31">Row 3, Column 1.</param>
        /// <param name="m02">Row 0, Column 2.</param>
        /// <param name="m12">Row 1, Column 2.</param>
        /// <param name="m22">Row 2, Column 2.</param>
        /// <param name="m32">Row 3, Column 2.</param>
        /// <param name="m03">Row 0, Column 3.</param>
        /// <param name="m13">Row 1, Column 3.</param>
        /// <param name="m23">Row 2, Column 3.</param>
        /// <param name="m33">Row 3, Column 3.</param>
        /// <remarks>
        /// Elements match the contiguous 64-byte column-major VFPU register layout.
        /// </remarks>
        public PspMatrix4x4(
            float m00, float m10, float m20, float m30,
            float m01, float m11, float m21, float m31,
            float m02, float m12, float m22, float m32,
            float m03, float m13, float m23, float m33)
        {
            M00 = m00;
            M10 = m10;
            M20 = m20;
            M30 = m30;
            M01 = m01;
            M11 = m11;
            M21 = m21;
            M31 = m31;
            M02 = m02;
            M12 = m12;
            M22 = m22;
            M32 = m32;
            M03 = m03;
            M13 = m13;
            M23 = m23;
            M33 = m33;
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Writes all 16 column-major elements into <paramref name="destination"/>.
        /// </summary>
        /// <param name="destination">Destination span of length at least 16.</param>
        /// <remarks>
        /// Intended for direct upload to <c>GuContext.SetMatrix</c>.
        /// </remarks>
        public void CopyTo(Span<float> destination)
        {
            if (destination.Length < 16)
            {
                throw new ArgumentException("Destination span must contain at least 16 floats.", nameof(destination));
            }

            destination[0] = M00;
            destination[1] = M10;
            destination[2] = M20;
            destination[3] = M30;
            destination[4] = M01;
            destination[5] = M11;
            destination[6] = M21;
            destination[7] = M31;
            destination[8] = M02;
            destination[9] = M12;
            destination[10] = M22;
            destination[11] = M32;
            destination[12] = M03;
            destination[13] = M13;
            destination[14] = M23;
            destination[15] = M33;
        }

        /// <summary>
        /// Creates a right-handed view matrix matching <c>sceGumLookAt</c>.
        /// </summary>
        /// <param name="eye">Camera world position.</param>
        /// <param name="target">World point the camera looks toward.</param>
        /// <param name="up">World up vector.</param>
        /// <returns>
        /// A column-major view transformation matrix.
        /// </returns>
        /// <remarks>
        /// Places camera-forward along <c>-Z</c> in view space.
        /// </remarks>
        public static PspMatrix4x4 CreateLookAt(PspVector3 eye, PspVector3 target, PspVector3 up)
        {
            PspVector3 zAxis = PspVector3.Normalize(eye - target);
            PspVector3 xAxis = PspVector3.Normalize(PspVector3.Cross(up, zAxis));
            PspVector3 yAxis = PspVector3.Cross(zAxis, xAxis);

            float tx = -PspVector3.Dot(xAxis, eye);
            float ty = -PspVector3.Dot(yAxis, eye);
            float tz = -PspVector3.Dot(zAxis, eye);

            return new PspMatrix4x4(
                xAxis.X, yAxis.X, zAxis.X, 0.0f,
                xAxis.Y, yAxis.Y, zAxis.Y, 0.0f,
                xAxis.Z, yAxis.Z, zAxis.Z, 0.0f,
                tx, ty, tz, 1.0f);
        }

        /// <summary>
        /// Creates a right-handed orthographic projection matrix matching <c>sceGumOrtho</c>.
        /// </summary>
        /// <param name="left">Left clipping plane.</param>
        /// <param name="right">Right clipping plane.</param>
        /// <param name="bottom">Bottom clipping plane.</param>
        /// <param name="top">Top clipping plane.</param>
        /// <param name="near">Near clipping plane distance.</param>
        /// <param name="far">Far clipping plane distance.</param>
        /// <returns>
        /// A column-major orthographic projection matrix.
        /// </returns>
        /// <remarks>
        /// Validates non-degenerate bounds fail-first.
        /// </remarks>
        public static PspMatrix4x4 CreateOrthographic(float left, float right, float bottom, float top, float near, float far)
        {
            if (right == left)
            {
                throw new ArgumentException("Orthographic right and left planes cannot be equal.", nameof(right));
            }

            if (top == bottom)
            {
                throw new ArgumentException("Orthographic top and bottom planes cannot be equal.", nameof(top));
            }

            if (far == near)
            {
                throw new ArgumentException("Orthographic far and near planes cannot be equal.", nameof(far));
            }

            float invW = 1.0f / (right - left);
            float invH = 1.0f / (top - bottom);
            float invD = 1.0f / (far - near);

            return new PspMatrix4x4(
                2.0f * invW, 0.0f, 0.0f, 0.0f,
                0.0f, 2.0f * invH, 0.0f, 0.0f,
                0.0f, 0.0f, -2.0f * invD, 0.0f,
                -(right + left) * invW, -(top + bottom) * invH, -(far + near) * invD, 1.0f);
        }

        /// <summary>
        /// Creates a right-handed perspective projection matrix matching <c>sceGumPerspective</c>.
        /// </summary>
        /// <param name="fovyRadians">Vertical field of view in radians (must be in <c>(0, pi)</c>).</param>
        /// <param name="aspect">Viewport aspect ratio (<c>width / height</c>, must be positive).</param>
        /// <param name="near">Near clipping plane distance (must be positive).</param>
        /// <param name="far">Far clipping plane distance (must be greater than <paramref name="near"/>).</param>
        /// <returns>
        /// A column-major perspective projection matrix.
        /// </returns>
        /// <remarks>
        /// Maps view-space depth <c>[-near, -far]</c> to normalized device coordinates <c>[-1, 1]</c>.
        /// </remarks>
        public static PspMatrix4x4 CreatePerspectiveFieldOfView(float fovyRadians, float aspect, float near, float far)
        {
            if (fovyRadians <= 0.0f || fovyRadians >= MathF.PI)
            {
                throw new ArgumentOutOfRangeException(nameof(fovyRadians), fovyRadians, "Vertical field of view must be in (0, pi) radians.");
            }

            if (aspect <= 0.0f)
            {
                throw new ArgumentOutOfRangeException(nameof(aspect), aspect, "Aspect ratio must be positive.");
            }

            if (near <= 0.0f)
            {
                throw new ArgumentOutOfRangeException(nameof(near), near, "Near plane distance must be positive.");
            }

            if (far <= near)
            {
                throw new ArgumentOutOfRangeException(nameof(far), far, "Far plane distance must be greater than near plane distance.");
            }

            float f = 1.0f / MathF.Tan(fovyRadians * 0.5f);
            float invRange = 1.0f / (near - far);

            return new PspMatrix4x4(
                f / aspect, 0.0f, 0.0f, 0.0f,
                0.0f, f, 0.0f, 0.0f,
                0.0f, 0.0f, (far + near) * invRange, -1.0f,
                0.0f, 0.0f, 2.0f * far * near * invRange, 0.0f);
        }

        /// <summary>
        /// Creates a rotation matrix around the X axis.
        /// </summary>
        /// <param name="radians">Counter-clockwise rotation angle in radians.</param>
        /// <returns>
        /// Column-major X-rotation matrix.
        /// </returns>
        /// <remarks>
        /// Follows standard right-handed rotation conventions.
        /// </remarks>
        public static PspMatrix4x4 CreateRotationX(float radians)
        {
            (float s, float c) = MathF.SinCos(radians);

            return new PspMatrix4x4(
                1.0f, 0.0f, 0.0f, 0.0f,
                0.0f, c, s, 0.0f,
                0.0f, -s, c, 0.0f,
                0.0f, 0.0f, 0.0f, 1.0f);
        }

        /// <summary>
        /// Creates a rotation matrix around the Y axis.
        /// </summary>
        /// <param name="radians">Counter-clockwise rotation angle in radians.</param>
        /// <returns>
        /// Column-major Y-rotation matrix.
        /// </returns>
        /// <remarks>
        /// Follows standard right-handed rotation conventions.
        /// </remarks>
        public static PspMatrix4x4 CreateRotationY(float radians)
        {
            (float s, float c) = MathF.SinCos(radians);

            return new PspMatrix4x4(
                c, 0.0f, -s, 0.0f,
                0.0f, 1.0f, 0.0f, 0.0f,
                s, 0.0f, c, 0.0f,
                0.0f, 0.0f, 0.0f, 1.0f);
        }

        /// <summary>
        /// Creates a rotation matrix around the Z axis.
        /// </summary>
        /// <param name="radians">Counter-clockwise rotation angle in radians.</param>
        /// <returns>
        /// Column-major Z-rotation matrix.
        /// </returns>
        /// <remarks>
        /// Follows standard right-handed rotation conventions.
        /// </remarks>
        public static PspMatrix4x4 CreateRotationZ(float radians)
        {
            (float s, float c) = MathF.SinCos(radians);

            return new PspMatrix4x4(
                c, s, 0.0f, 0.0f,
                -s, c, 0.0f, 0.0f,
                0.0f, 0.0f, 1.0f, 0.0f,
                0.0f, 0.0f, 0.0f, 1.0f);
        }

        /// <summary>
        /// Creates a non-uniform scaling matrix.
        /// </summary>
        /// <param name="x">X scale factor.</param>
        /// <param name="y">Y scale factor.</param>
        /// <param name="z">Z scale factor.</param>
        /// <returns>
        /// Column-major scale matrix.
        /// </returns>
        /// <remarks>
        /// Places <paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/> along the main diagonal.
        /// </remarks>
        public static PspMatrix4x4 CreateScale(float x, float y, float z)
        {
            return new PspMatrix4x4(
                x, 0.0f, 0.0f, 0.0f,
                0.0f, y, 0.0f, 0.0f,
                0.0f, 0.0f, z, 0.0f,
                0.0f, 0.0f, 0.0f, 1.0f);
        }

        /// <summary>
        /// Creates a 3D translation matrix.
        /// </summary>
        /// <param name="x">X translation.</param>
        /// <param name="y">Y translation.</param>
        /// <param name="z">Z translation.</param>
        /// <returns>
        /// Column-major translation matrix.
        /// </returns>
        /// <remarks>
        /// Places translation in column 3 (<c>M03, M13, M23</c>).
        /// </remarks>
        public static PspMatrix4x4 CreateTranslation(float x, float y, float z)
        {
            return new PspMatrix4x4(
                1.0f, 0.0f, 0.0f, 0.0f,
                0.0f, 1.0f, 0.0f, 0.0f,
                0.0f, 0.0f, 1.0f, 0.0f,
                x, y, z, 1.0f);
        }

        /// <inheritdoc/>
        public bool Equals(PspMatrix4x4 other)
        {
            return M00.Equals(other.M00) && M10.Equals(other.M10) && M20.Equals(other.M20) && M30.Equals(other.M30) &&
                M01.Equals(other.M01) && M11.Equals(other.M11) && M21.Equals(other.M21) && M31.Equals(other.M31) &&
                M02.Equals(other.M02) && M12.Equals(other.M12) && M22.Equals(other.M22) && M32.Equals(other.M32) &&
                M03.Equals(other.M03) && M13.Equals(other.M13) && M23.Equals(other.M23) && M33.Equals(other.M33);
        }

        /// <inheritdoc/>
        public override bool Equals(object? obj)
        {
            return obj is PspMatrix4x4 other && Equals(other);
        }

        /// <inheritdoc/>
        public override int GetHashCode()
        {
            HashCode hash = new();
            hash.Add(M00);
            hash.Add(M10);
            hash.Add(M20);
            hash.Add(M30);
            hash.Add(M01);
            hash.Add(M11);
            hash.Add(M21);
            hash.Add(M31);
            hash.Add(M02);
            hash.Add(M12);
            hash.Add(M22);
            hash.Add(M32);
            hash.Add(M03);
            hash.Add(M13);
            hash.Add(M23);
            hash.Add(M33);

            return hash.ToHashCode();
        }

        /// <summary>
        /// Multiplies two column-major 4x4 matrices (<c>left * right</c>).
        /// </summary>
        /// <param name="left">Left matrix.</param>
        /// <param name="right">Right matrix.</param>
        /// <returns>
        /// The product matrix <c>left * right</c>.
        /// </returns>
        /// <remarks>
        /// Transforming a column vector <c>v</c> by <c>Multiply(A, B)</c> computes <c>A * (B * v)</c>.
        /// </remarks>
        public static PspMatrix4x4 Multiply(in PspMatrix4x4 left, in PspMatrix4x4 right)
        {
            return new PspMatrix4x4(
                (left.M00 * right.M00) + (left.M01 * right.M10) + (left.M02 * right.M20) + (left.M03 * right.M30),
                (left.M10 * right.M00) + (left.M11 * right.M10) + (left.M12 * right.M20) + (left.M13 * right.M30),
                (left.M20 * right.M00) + (left.M21 * right.M10) + (left.M22 * right.M20) + (left.M23 * right.M30),
                (left.M30 * right.M00) + (left.M31 * right.M10) + (left.M32 * right.M20) + (left.M33 * right.M30),

                (left.M00 * right.M01) + (left.M01 * right.M11) + (left.M02 * right.M21) + (left.M03 * right.M31),
                (left.M10 * right.M01) + (left.M11 * right.M11) + (left.M12 * right.M21) + (left.M13 * right.M31),
                (left.M20 * right.M01) + (left.M21 * right.M11) + (left.M22 * right.M21) + (left.M23 * right.M31),
                (left.M30 * right.M01) + (left.M31 * right.M11) + (left.M32 * right.M21) + (left.M33 * right.M31),

                (left.M00 * right.M02) + (left.M01 * right.M12) + (left.M02 * right.M22) + (left.M03 * right.M32),
                (left.M10 * right.M02) + (left.M11 * right.M12) + (left.M12 * right.M22) + (left.M13 * right.M32),
                (left.M20 * right.M02) + (left.M21 * right.M12) + (left.M22 * right.M22) + (left.M23 * right.M32),
                (left.M30 * right.M02) + (left.M31 * right.M12) + (left.M32 * right.M22) + (left.M33 * right.M32),

                (left.M00 * right.M03) + (left.M01 * right.M13) + (left.M02 * right.M23) + (left.M03 * right.M33),
                (left.M10 * right.M03) + (left.M11 * right.M13) + (left.M12 * right.M23) + (left.M13 * right.M33),
                (left.M20 * right.M03) + (left.M21 * right.M13) + (left.M22 * right.M23) + (left.M23 * right.M33),
                (left.M30 * right.M03) + (left.M31 * right.M13) + (left.M32 * right.M23) + (left.M33 * right.M33));
        }

        /// <summary>
        /// Transforms a 4D column vector <c>(v.X, v.Y, v.Z, v.W)</c> by <paramref name="matrix"/>.
        /// </summary>
        /// <param name="matrix">Transformation matrix.</param>
        /// <param name="vector">Input column vector.</param>
        /// <returns>
        /// Transformed 4D vector.
        /// </returns>
        /// <remarks>
        /// Computes <c>matrix * vector</c>.
        /// </remarks>
        public static PspVector4 Transform(in PspMatrix4x4 matrix, PspVector4 vector)
        {
            return new PspVector4(
                (matrix.M00 * vector.X) + (matrix.M01 * vector.Y) + (matrix.M02 * vector.Z) + (matrix.M03 * vector.W),
                (matrix.M10 * vector.X) + (matrix.M11 * vector.Y) + (matrix.M12 * vector.Z) + (matrix.M13 * vector.W),
                (matrix.M20 * vector.X) + (matrix.M21 * vector.Y) + (matrix.M22 * vector.Z) + (matrix.M23 * vector.W),
                (matrix.M30 * vector.X) + (matrix.M31 * vector.Y) + (matrix.M32 * vector.Z) + (matrix.M33 * vector.W));
        }

        /// <summary>
        /// Multiplies two matrices.
        /// </summary>
        /// <param name="left">Left matrix.</param>
        /// <param name="right">Right matrix.</param>
        /// <returns>
        /// Matrix product.
        /// </returns>
        /// <remarks>
        /// Calls <see cref="Multiply"/>.
        /// </remarks>
        public static PspMatrix4x4 operator *(in PspMatrix4x4 left, in PspMatrix4x4 right)
        {
            return Multiply(in left, in right);
        }

        /// <summary>
        /// Compares two matrices for exact equality.
        /// </summary>
        /// <param name="left">Left matrix.</param>
        /// <param name="right">Right matrix.</param>
        /// <returns>
        /// <see langword="true"/> if equal; otherwise, <see langword="false"/>.
        /// </returns>
        /// <remarks>
        /// Uses <see cref="Equals(PspMatrix4x4)"/>.
        /// </remarks>
        public static bool operator ==(in PspMatrix4x4 left, in PspMatrix4x4 right)
        {
            return left.Equals(right);
        }

        /// <summary>
        /// Compares two matrices for inequality.
        /// </summary>
        /// <param name="left">Left matrix.</param>
        /// <param name="right">Right matrix.</param>
        /// <returns>
        /// <see langword="true"/> if not equal; otherwise, <see langword="false"/>.
        /// </returns>
        /// <remarks>
        /// Uses <see cref="Equals(PspMatrix4x4)"/>.
        /// </remarks>
        public static bool operator !=(in PspMatrix4x4 left, in PspMatrix4x4 right)
        {
            return !left.Equals(right);
        }

        #endregion
    }
}
