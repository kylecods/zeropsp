using System;

namespace ZeroPsp.Gum
{
    /// <summary>
    /// Single-precision 3-component vector for PSP 3D transformations and lighting.
    /// </summary>
    /// <remarks>
    /// Value type laid out sequentially as three IEEE-754 floats (<c>X</c>, <c>Y</c>, <c>Z</c>).
    /// </remarks>
    public readonly struct PspVector3 : IEquatable<PspVector3>
    {
        #region Fields

        /// <summary>
        /// X coordinate.
        /// </summary>
        public readonly float X;

        /// <summary>
        /// Y coordinate.
        /// </summary>
        public readonly float Y;

        /// <summary>
        /// Z coordinate.
        /// </summary>
        public readonly float Z;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the vector <c>(1, 1, 1)</c>.
        /// </summary>
        public static PspVector3 One => new(1.0f, 1.0f, 1.0f);

        /// <summary>
        /// Gets the unit X vector <c>(1, 0, 0)</c>.
        /// </summary>
        public static PspVector3 UnitX => new(1.0f, 0.0f, 0.0f);

        /// <summary>
        /// Gets the unit Y vector <c>(0, 1, 0)</c>.
        /// </summary>
        public static PspVector3 UnitY => new(0.0f, 1.0f, 0.0f);

        /// <summary>
        /// Gets the unit Z vector <c>(0, 0, 1)</c>.
        /// </summary>
        public static PspVector3 UnitZ => new(0.0f, 0.0f, 1.0f);

        /// <summary>
        /// Gets the zero vector <c>(0, 0, 0)</c>.
        /// </summary>
        public static PspVector3 Zero => new(0.0f, 0.0f, 0.0f);

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new <see cref="PspVector3"/>.
        /// </summary>
        /// <param name="x">X component.</param>
        /// <param name="y">Y component.</param>
        /// <param name="z">Z component.</param>
        /// <remarks>
        /// All components are stored directly without normalization.
        /// </remarks>
        public PspVector3(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Computes the component-wise sum of two vectors.
        /// </summary>
        /// <param name="left">Left operand.</param>
        /// <param name="right">Right operand.</param>
        /// <returns>
        /// The resulting sum vector.
        /// </returns>
        /// <remarks>
        /// Equivalent to <c>left + right</c>.
        /// </remarks>
        public static PspVector3 Add(PspVector3 left, PspVector3 right)
        {
            return new PspVector3(left.X + right.X, left.Y + right.Y, left.Z + right.Z);
        }

        /// <summary>
        /// Computes the 3D cross product <c>left × right</c>.
        /// </summary>
        /// <param name="left">Left vector.</param>
        /// <param name="right">Right vector.</param>
        /// <returns>
        /// The perpendicular cross-product vector.
        /// </returns>
        /// <remarks>
        /// Uses right-handed coordinates.
        /// </remarks>
        public static PspVector3 Cross(PspVector3 left, PspVector3 right)
        {
            return new PspVector3(
                (left.Y * right.Z) - (left.Z * right.Y),
                (left.Z * right.X) - (left.X * right.Z),
                (left.X * right.Y) - (left.Y * right.X));
        }

        /// <summary>
        /// Computes the Euclidean distance between two points.
        /// </summary>
        /// <param name="left">First point.</param>
        /// <param name="right">Second point.</param>
        /// <returns>
        /// The scalar distance between <paramref name="left"/> and <paramref name="right"/>.
        /// </returns>
        /// <remarks>
        /// Computed as <c>(left - right).Length()</c>.
        /// </remarks>
        public static float Distance(PspVector3 left, PspVector3 right)
        {
            return Subtract(left, right).Length();
        }

        /// <summary>
        /// Computes the scalar dot product of two vectors.
        /// </summary>
        /// <param name="left">Left vector.</param>
        /// <param name="right">Right vector.</param>
        /// <returns>
        /// The dot product <c>left.X*right.X + left.Y*right.Y + left.Z*right.Z</c>.
        /// </returns>
        /// <remarks>
        /// Positive when vectors point in the same half-space.
        /// </remarks>
        public static float Dot(PspVector3 left, PspVector3 right)
        {
            return (left.X * right.X) + (left.Y * right.Y) + (left.Z * right.Z);
        }

        /// <inheritdoc/>
        public bool Equals(PspVector3 other)
        {
            return X.Equals(other.X) && Y.Equals(other.Y) && Z.Equals(other.Z);
        }

        /// <inheritdoc/>
        public override bool Equals(object? obj)
        {
            return obj is PspVector3 other && Equals(other);
        }

        /// <inheritdoc/>
        public override int GetHashCode()
        {
            return HashCode.Combine(X, Y, Z);
        }

        /// <summary>
        /// Computes the Euclidean length of this vector.
        /// </summary>
        /// <returns>
        /// The non-negative magnitude of the vector.
        /// </returns>
        /// <remarks>
        /// Uses single-precision <see cref="MathF.Sqrt"/>.
        /// </remarks>
        public float Length()
        {
            return MathF.Sqrt(LengthSquared());
        }

        /// <summary>
        /// Computes the squared Euclidean length of this vector.
        /// </summary>
        /// <returns>
        /// <c>X*X + Y*Y + Z*Z</c>.
        /// </returns>
        /// <remarks>
        /// Avoids square root when only relative magnitudes are compared.
        /// </remarks>
        public float LengthSquared()
        {
            return (X * X) + (Y * Y) + (Z * Z);
        }

        /// <summary>
        /// Linearly interpolates between <paramref name="start"/> and <paramref name="end"/> by <paramref name="t"/>.
        /// </summary>
        /// <param name="start">Start vector (<c>t = 0</c>).</param>
        /// <param name="end">End vector (<c>t = 1</c>).</param>
        /// <param name="t">Interpolation factor.</param>
        /// <returns>
        /// The interpolated vector.
        /// </returns>
        /// <remarks>
        /// Does not clamp <paramref name="t"/>.
        /// </remarks>
        public static PspVector3 Lerp(PspVector3 start, PspVector3 end, float t)
        {
            return new PspVector3(
                start.X + ((end.X - start.X) * t),
                start.Y + ((end.Y - start.Y) * t),
                start.Z + ((end.Z - start.Z) * t));
        }

        /// <summary>
        /// Returns a unit-length vector pointing in the same direction, or <see cref="Zero"/> if the length is zero.
        /// </summary>
        /// <param name="value">Input vector.</param>
        /// <returns>
        /// Normalized unit vector or <see cref="Zero"/>.
        /// </returns>
        /// <remarks>
        /// Safe against division by zero.
        /// </remarks>
        public static PspVector3 Normalize(PspVector3 value)
        {
            float length = value.Length();

            if (length == 0.0f)
            {
                return Zero;
            }

            float inv = 1.0f / length;

            return new PspVector3(value.X * inv, value.Y * inv, value.Z * inv);
        }

        /// <summary>
        /// Multiplies all components of <paramref name="value"/> by <paramref name="scalar"/>.
        /// </summary>
        /// <param name="value">Input vector.</param>
        /// <param name="scalar">Scalar factor.</param>
        /// <returns>
        /// Scaled vector.
        /// </returns>
        /// <remarks>
        /// Equivalent to <c>value * scalar</c>.
        /// </remarks>
        public static PspVector3 Scale(PspVector3 value, float scalar)
        {
            return new PspVector3(value.X * scalar, value.Y * scalar, value.Z * scalar);
        }

        /// <summary>
        /// Computes the component-wise difference <c>left - right</c>.
        /// </summary>
        /// <param name="left">Left operand.</param>
        /// <param name="right">Right operand.</param>
        /// <returns>
        /// The resulting difference vector.
        /// </returns>
        /// <remarks>
        /// Equivalent to <c>left - right</c>.
        /// </remarks>
        public static PspVector3 Subtract(PspVector3 left, PspVector3 right)
        {
            return new PspVector3(left.X - right.X, left.Y - right.Y, left.Z - right.Z);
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
        /// Calls <see cref="Add"/>.
        /// </remarks>
        public static PspVector3 operator +(PspVector3 left, PspVector3 right)
        {
            return Add(left, right);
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
        /// Calls <see cref="Subtract"/>.
        /// </remarks>
        public static PspVector3 operator -(PspVector3 left, PspVector3 right)
        {
            return Subtract(left, right);
        }

        /// <summary>
        /// Negates a vector.
        /// </summary>
        /// <param name="value">Vector to negate.</param>
        /// <returns>
        /// Negated vector.
        /// </returns>
        /// <remarks>
        /// Flips the sign of all three components.
        /// </remarks>
        public static PspVector3 operator -(PspVector3 value)
        {
            return new PspVector3(-value.X, -value.Y, -value.Z);
        }

        /// <summary>
        /// Scales a vector by a scalar.
        /// </summary>
        /// <param name="value">Vector to scale.</param>
        /// <param name="scalar">Scalar multiplier.</param>
        /// <returns>
        /// Scaled vector.
        /// </returns>
        /// <remarks>
        /// Calls <see cref="Scale"/>.
        /// </remarks>
        public static PspVector3 operator *(PspVector3 value, float scalar)
        {
            return Scale(value, scalar);
        }

        /// <summary>
        /// Compares two vectors for exact component equality.
        /// </summary>
        /// <param name="left">Left operand.</param>
        /// <param name="right">Right operand.</param>
        /// <returns>
        /// <see langword="true"/> if equal; otherwise, <see langword="false"/>.
        /// </returns>
        /// <remarks>
        /// Uses <see cref="Equals(PspVector3)"/>.
        /// </remarks>
        public static bool operator ==(PspVector3 left, PspVector3 right)
        {
            return left.Equals(right);
        }

        /// <summary>
        /// Compares two vectors for inequality.
        /// </summary>
        /// <param name="left">Left operand.</param>
        /// <param name="right">Right operand.</param>
        /// <returns>
        /// <see langword="true"/> if not equal; otherwise, <see langword="false"/>.
        /// </returns>
        /// <remarks>
        /// Uses <see cref="Equals(PspVector3)"/>.
        /// </remarks>
        public static bool operator !=(PspVector3 left, PspVector3 right)
        {
            return !left.Equals(right);
        }

        #endregion
    }
}
