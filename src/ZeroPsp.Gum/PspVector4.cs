using System;

namespace ZeroPsp.Gum
{
    /// <summary>
    /// Single-precision 4-component vector matching PSP VFPU quad registers (<c>C000</c>.. <c>C730</c>).
    /// </summary>
    /// <remarks>
    /// Value type laid out sequentially as four IEEE-754 floats (<c>X</c>, <c>Y</c>, <c>Z</c>, <c>W</c>).
    /// </remarks>
    public readonly struct PspVector4 : IEquatable<PspVector4>
    {
        #region Fields

        /// <summary>
        /// X component.
        /// </summary>
        public readonly float X;

        /// <summary>
        /// Y component.
        /// </summary>
        public readonly float Y;

        /// <summary>
        /// Z component.
        /// </summary>
        public readonly float Z;

        /// <summary>
        /// W component.
        /// </summary>
        public readonly float W;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the vector <c>(1, 1, 1, 1)</c>.
        /// </summary>
        public static PspVector4 One => new(1.0f, 1.0f, 1.0f, 1.0f);

        /// <summary>
        /// Gets the zero vector <c>(0, 0, 0, 0)</c>.
        /// </summary>
        public static PspVector4 Zero => new(0.0f, 0.0f, 0.0f, 0.0f);

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new <see cref="PspVector4"/>.
        /// </summary>
        /// <param name="x">X component.</param>
        /// <param name="y">Y component.</param>
        /// <param name="z">Z component.</param>
        /// <param name="w">W component.</param>
        /// <remarks>
        /// Stored sequentially for direct VFPU quad consumption.
        /// </remarks>
        public PspVector4(float x, float y, float z, float w)
        {
            X = x;
            Y = y;
            Z = z;
            W = w;
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Computes the 4-component dot product.
        /// </summary>
        /// <param name="left">Left vector.</param>
        /// <param name="right">Right vector.</param>
        /// <returns>
        /// The scalar dot product.
        /// </returns>
        /// <remarks>
        /// Sums <c>X*X + Y*Y + Z*Z + W*W</c>.
        /// </remarks>
        public static float Dot(PspVector4 left, PspVector4 right)
        {
            return (left.X * right.X) + (left.Y * right.Y) + (left.Z * right.Z) + (left.W * right.W);
        }

        /// <inheritdoc/>
        public bool Equals(PspVector4 other)
        {
            return X.Equals(other.X) && Y.Equals(other.Y) && Z.Equals(other.Z) && W.Equals(other.W);
        }

        /// <inheritdoc/>
        public override bool Equals(object? obj)
        {
            return obj is PspVector4 other && Equals(other);
        }

        /// <inheritdoc/>
        public override int GetHashCode()
        {
            return HashCode.Combine(X, Y, Z, W);
        }

        /// <summary>
        /// Computes the Euclidean length of this 4D vector.
        /// </summary>
        /// <returns>
        /// Non-negative vector magnitude.
        /// </returns>
        /// <remarks>
        /// Uses <see cref="MathF.Sqrt"/>.
        /// </remarks>
        public float Length()
        {
            return MathF.Sqrt(LengthSquared());
        }

        /// <summary>
        /// Computes the squared length of this 4D vector.
        /// </summary>
        /// <returns>
        /// Squared magnitude.
        /// </returns>
        /// <remarks>
        /// Equivalent to <c>Dot(this, this)</c>.
        /// </remarks>
        public float LengthSquared()
        {
            return Dot(this, this);
        }

        /// <summary>
        /// Returns a normalized unit vector, or <see cref="Zero"/> if length is zero.
        /// </summary>
        /// <param name="value">Input vector.</param>
        /// <returns>
        /// Unit-length vector or <see cref="Zero"/>.
        /// </returns>
        /// <remarks>
        /// Safe against division by zero.
        /// </remarks>
        public static PspVector4 Normalize(PspVector4 value)
        {
            float length = value.Length();

            if (length == 0.0f)
            {
                return Zero;
            }

            float inv = 1.0f / length;

            return new PspVector4(value.X * inv, value.Y * inv, value.Z * inv, value.W * inv);
        }

        /// <summary>
        /// Multiplies all components by <paramref name="scalar"/>.
        /// </summary>
        /// <param name="value">Input vector.</param>
        /// <param name="scalar">Scalar factor.</param>
        /// <returns>
        /// Scaled vector.
        /// </returns>
        /// <remarks>
        /// Equivalent to <c>value * scalar</c>.
        /// </remarks>
        public static PspVector4 Scale(PspVector4 value, float scalar)
        {
            return new PspVector4(value.X * scalar, value.Y * scalar, value.Z * scalar, value.W * scalar);
        }

        /// <summary>
        /// Adds two vectors.
        /// </summary>
        /// <param name="left">Left operand.</param>
        /// <param name="right">Right operand.</param>
        /// <returns>
        /// Component-wise sum.
        /// </returns>
        /// <remarks>
        /// Adds all four components.
        /// </remarks>
        public static PspVector4 operator +(PspVector4 left, PspVector4 right)
        {
            return new PspVector4(left.X + right.X, left.Y + right.Y, left.Z + right.Z, left.W + right.W);
        }

        /// <summary>
        /// Subtracts two vectors.
        /// </summary>
        /// <param name="left">Left operand.</param>
        /// <param name="right">Right operand.</param>
        /// <returns>
        /// Component-wise difference.
        /// </returns>
        /// <remarks>
        /// Subtracts all four components.
        /// </remarks>
        public static PspVector4 operator -(PspVector4 left, PspVector4 right)
        {
            return new PspVector4(left.X - right.X, left.Y - right.Y, left.Z - right.Z, left.W - right.W);
        }

        /// <summary>
        /// Scales a vector by a scalar.
        /// </summary>
        /// <param name="value">Input vector.</param>
        /// <param name="scalar">Scalar factor.</param>
        /// <returns>
        /// Scaled vector.
        /// </returns>
        /// <remarks>
        /// Calls <see cref="Scale"/>.
        /// </remarks>
        public static PspVector4 operator *(PspVector4 value, float scalar)
        {
            return Scale(value, scalar);
        }

        /// <summary>
        /// Compares two 4D vectors for exact equality.
        /// </summary>
        /// <param name="left">Left operand.</param>
        /// <param name="right">Right operand.</param>
        /// <returns>
        /// <see langword="true"/> if equal; otherwise, <see langword="false"/>.
        /// </returns>
        /// <remarks>
        /// Uses <see cref="Equals(PspVector4)"/>.
        /// </remarks>
        public static bool operator ==(PspVector4 left, PspVector4 right)
        {
            return left.Equals(right);
        }

        /// <summary>
        /// Compares two 4D vectors for inequality.
        /// </summary>
        /// <param name="left">Left operand.</param>
        /// <param name="right">Right operand.</param>
        /// <returns>
        /// <see langword="true"/> if not equal; otherwise, <see langword="false"/>.
        /// </returns>
        /// <remarks>
        /// Uses <see cref="Equals(PspVector4)"/>.
        /// </remarks>
        public static bool operator !=(PspVector4 left, PspVector4 right)
        {
            return !left.Equals(right);
        }

        #endregion
    }
}
