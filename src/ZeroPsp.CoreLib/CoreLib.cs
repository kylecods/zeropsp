using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace System
{
    public unsafe class Object
    {
        internal Internal.Runtime.MethodTable* m_pEEType;

        public Object()
        {
        }

        ~Object()
        {
        }

        internal void SetMethodTable(Internal.Runtime.MethodTable* methodTable)
        {
            m_pEEType = methodTable;
        }

        public virtual bool Equals(object obj)
        {
            return ReferenceEquals(this, obj);
        }

        public virtual int GetHashCode()
        {
            return 0;
        }

        public virtual string ToString()
        {
            return "System.Object";
        }

        public static bool ReferenceEquals(object objA, object objB)
        {
            return objA == objB;
        }
    }

    public abstract class ValueType : Object
    {
    }

    public abstract class Enum : ValueType
    {
    }

    public struct Void
    {
    }

    public struct Boolean
    {
    }

    public struct Byte
    {
    }

    public struct SByte
    {
    }

    public struct Int16
    {
    }

    public struct UInt16
    {
    }

    public struct Int32
    {
    }

    public struct UInt32
    {
    }

    public struct Int64
    {
    }

    public struct UInt64
    {
    }

    public struct IntPtr
    {
        internal unsafe void* _value;

        public static readonly IntPtr Zero;

        public unsafe IntPtr(void* value)
        {
            _value = value;
        }

        public unsafe IntPtr(int value)
        {
            _value = (void*)value;
        }

        public unsafe IntPtr(long value)
        {
            _value = (void*)(int)value;
        }

        public static unsafe explicit operator IntPtr(int value) => new IntPtr(value);
        public static unsafe explicit operator IntPtr(void* value) => new IntPtr(value);
        public static unsafe explicit operator void*(IntPtr value) => value._value;
        public static unsafe explicit operator int(IntPtr value) => (int)value._value;
        public static unsafe bool operator ==(IntPtr a, IntPtr b) => a._value == b._value;
        public static unsafe bool operator !=(IntPtr a, IntPtr b) => a._value != b._value;

        public override unsafe bool Equals(object obj)
        {
            return obj is IntPtr other && _value == other._value;
        }

        public override unsafe int GetHashCode()
        {
            return (int)_value;
        }
    }

    public struct UIntPtr
    {
        internal unsafe void* _value;

        public static readonly UIntPtr Zero;

        public static UIntPtr MaxValue => (UIntPtr)0xFFFFFFFFu;

        public unsafe UIntPtr(uint value)
        {
            _value = (void*)value;
        }

        public unsafe UIntPtr(void* value)
        {
            _value = value;
        }

        public static unsafe explicit operator UIntPtr(uint value) => new UIntPtr(value);
        public static unsafe explicit operator uint(UIntPtr value) => (uint)value._value;
        public static unsafe explicit operator void*(UIntPtr value) => value._value;
        public static unsafe bool operator ==(UIntPtr a, UIntPtr b) => a._value == b._value;
        public static unsafe bool operator !=(UIntPtr a, UIntPtr b) => a._value != b._value;

        public override unsafe bool Equals(object obj)
        {
            return obj is UIntPtr other && _value == other._value;
        }

        public override unsafe int GetHashCode()
        {
            return (int)(uint)_value;
        }
    }

    public struct Single : IEquatable<float>
    {
        public bool Equals(float other)
        {
            float self = this;

            return self == other || (IsNaN(self) && IsNaN(other));
        }

        public static bool IsFinite(float f)
        {
            uint bits = BitConverter.SingleToUInt32Bits(f);

            return (bits & 0x7F800000u) != 0x7F800000u;
        }

        public static bool IsNaN(float f)
        {
            return (BitConverter.SingleToUInt32Bits(f) & 0x7FFFFFFFu) > 0x7F800000u;
        }
    }

    public struct Double
    {
    }

    public struct Char
    {
        public static bool IsWhiteSpace(char c)
        {
            return c == ' ' || (c >= '\t' && c <= '\r') || c == '\u00A0';
        }
    }

    public interface IDisposable
    {
        void Dispose();
    }

    public interface IEquatable<T>
    {
        bool Equals(T other);
    }

    public enum StringComparison
    {
        CurrentCulture = 0,
        CurrentCultureIgnoreCase = 1,
        InvariantCulture = 2,
        InvariantCultureIgnoreCase = 3,
        Ordinal = 4,
        OrdinalIgnoreCase = 5
    }

    public sealed unsafe class String : Object
    {
        internal int _stringLength;
        internal char _firstChar;

        private String()
        {
            _stringLength = 0;
            _firstChar = '\0';
        }

        public static readonly string Empty = "";

        public int Length => _stringLength;

        [IndexerName("Chars")]
        public char this[int index]
        {
            get
            {
                if ((uint)index >= (uint)_stringLength)
                {
                    Internal.Runtime.CompilerHelpers.ThrowHelpers.ThrowIndexOutOfRangeException();
                }

                return Unsafe.Add(ref _firstChar, index);
            }
        }

        public bool Contains(char value, StringComparison comparisonType)
        {
            for (int i = 0; i < _stringLength; i++)
            {
                if (Unsafe.Add(ref _firstChar, i) == value)
                {
                    return true;
                }
            }

            return false;
        }

        public static bool IsNullOrWhiteSpace(string value)
        {
            if (value == null)
            {
                return true;
            }

            for (int i = 0; i < value.Length; i++)
            {
                if (!char.IsWhiteSpace(value[i]))
                {
                    return false;
                }
            }

            return true;
        }

        public static string Concat(string str0, string str1, string str2)
        {
            int l0 = str0 != null ? str0.Length : 0;
            int l1 = str1 != null ? str1.Length : 0;
            int l2 = str2 != null ? str2.Length : 0;
            int total = l0 + l1 + l2;

            if (total == 0)
            {
                return Empty;
            }

            string result = FastAllocateString(total);
            fixed (char* dst = &result._firstChar)
            {
                int offset = 0;

                if (l0 > 0)
                {
                    fixed (char* s0 = &str0._firstChar)
                    {
                        for (int i = 0; i < l0; i++) { dst[offset + i] = s0[i]; }
                    }

                    offset += l0;
                }

                if (l1 > 0)
                {
                    fixed (char* s1 = &str1._firstChar)
                    {
                        for (int i = 0; i < l1; i++) { dst[offset + i] = s1[i]; }
                    }

                    offset += l1;
                }

                if (l2 > 0)
                {
                    fixed (char* s2 = &str2._firstChar)
                    {
                        for (int i = 0; i < l2; i++) { dst[offset + i] = s2[i]; }
                    }
                }
            }

            return result;
        }

        internal static string FastAllocateString(int length)
        {
            void* mt = "".m_pEEType;
            void* raw = ZeroPsp_AllocString(mt, length);

            return Unsafe.As<IntPtr, string>(ref *(IntPtr*)&raw);
        }

        [DllImport("__Internal", EntryPoint = "ZeroPsp_AllocString")]
        private static extern void* ZeroPsp_AllocString(void* stringMethodTable, int length);
    }

    public abstract class Array : Object
    {
        internal int _numComponents;

        protected Array()
        {
            _numComponents = 0;
        }

        public int Length => _numComponents;
    }

    internal class Array<T> : Array
    {
    }

    internal sealed class RawArrayData
    {
        public uint Length;
        public byte Data;

        private RawArrayData()
        {
            Length = 0u;
            Data = 0;
        }
    }

    public abstract class Delegate : Object
    {
    }

    public abstract class MulticastDelegate : Delegate
    {
    }

    public class Exception : Object
    {
        // zeropsp_rt.c reads this field directly (offset 4, right after the MethodTable pointer) to report fatal
        // exceptions on stderr, so it must remain the only instance field declared by Exception.
        private readonly string _message;

        public Exception()
        {
        }

        public Exception(string message)
        {
            _message = message;
        }

        public virtual string Message => _message ?? "Exception";
    }

    public class SystemException : Exception
    {
        public SystemException()
        {
        }

        public SystemException(string message)
            : base(message)
        {
        }
    }

    public class ArgumentException : SystemException
    {
        public ArgumentException()
        {
        }

        public ArgumentException(string message)
            : base(message)
        {
        }

        public ArgumentException(string message, string paramName)
            : base(message)
        {
        }

        public static void ThrowIfNullOrWhiteSpace(string argument, string paramName = null)
        {
            if (string.IsNullOrWhiteSpace(argument))
            {
                throw new ArgumentException("Argument cannot be null or whitespace.", paramName);
            }
        }
    }

    public class ArgumentNullException : ArgumentException
    {
        public ArgumentNullException()
        {
        }

        public ArgumentNullException(string paramName)
            : base("Value cannot be null.", paramName)
        {
        }

        public ArgumentNullException(string paramName, string message)
            : base(message, paramName)
        {
        }

        public static void ThrowIfNull(object argument, string paramName = null)
        {
            if (argument == null)
            {
                throw new ArgumentNullException(paramName);
            }
        }
    }

    public class ArgumentOutOfRangeException : ArgumentException
    {
        public ArgumentOutOfRangeException()
        {
        }

        public ArgumentOutOfRangeException(string paramName)
            : base("Argument is out of range.", paramName)
        {
        }

        public ArgumentOutOfRangeException(string paramName, string message)
            : base(message, paramName)
        {
        }

        public ArgumentOutOfRangeException(string paramName, object actualValue, string message)
            : base(message, paramName)
        {
        }
    }

    public class InvalidOperationException : SystemException
    {
        public InvalidOperationException()
        {
        }

        public InvalidOperationException(string message)
            : base(message)
        {
        }
    }

    public class ObjectDisposedException : InvalidOperationException
    {
        public ObjectDisposedException(string objectName)
            : base(objectName)
        {
        }

        public static void ThrowIf(bool condition, object instance)
        {
            if (condition)
            {
                throw new ObjectDisposedException("Object is disposed.");
            }
        }
    }

    public class OutOfMemoryException : SystemException
    {
        public OutOfMemoryException()
        {
        }

        public OutOfMemoryException(string message)
            : base(message)
        {
        }
    }

    public class OverflowException : SystemException
    {
        public OverflowException()
        {
        }

        public OverflowException(string message)
            : base(message)
        {
        }
    }

    public class ArrayTypeMismatchException : SystemException
    {
        public ArrayTypeMismatchException()
        {
        }

        public ArrayTypeMismatchException(string message)
            : base(message)
        {
        }
    }

    public class DivideByZeroException : SystemException
    {
        public DivideByZeroException()
        {
        }

        public DivideByZeroException(string message)
            : base(message)
        {
        }
    }

    public sealed class IndexOutOfRangeException : SystemException
    {
        public IndexOutOfRangeException()
        {
        }

        public IndexOutOfRangeException(string message)
            : base(message)
        {
        }
    }

    public class InvalidCastException : SystemException
    {
        public InvalidCastException()
        {
        }

        public InvalidCastException(string message)
            : base(message)
        {
        }
    }

    public sealed class InvalidProgramException : SystemException
    {
        public InvalidProgramException()
        {
        }

        public InvalidProgramException(string message)
            : base(message)
        {
        }
    }

    public class NotImplementedException : SystemException
    {
        public NotImplementedException()
        {
        }

        public NotImplementedException(string message)
            : base(message)
        {
        }
    }

    public class NullReferenceException : SystemException
    {
        public NullReferenceException()
        {
        }

        public NullReferenceException(string message)
            : base(message)
        {
        }
    }

    public class PlatformNotSupportedException : SystemException
    {
        public PlatformNotSupportedException()
        {
        }

        public PlatformNotSupportedException(string message)
            : base(message)
        {
        }
    }

    public struct RuntimeTypeHandle
    {
    }

    public struct RuntimeMethodHandle
    {
    }

    public struct RuntimeFieldHandle
    {
    }

    public abstract class Attribute : Object
    {
    }

    public sealed class AttributeUsageAttribute : Attribute
    {
        public bool AllowMultiple { get; set; }

        public bool Inherited { get; set; }

        public AttributeUsageAttribute(AttributeTargets validOn)
        {
        }
    }

    [Flags]
    public enum AttributeTargets
    {
        All = 0x7FFF,
        Assembly = 0x0001,
        Module = 0x0002,
        Class = 0x0004,
        Struct = 0x0008,
        Enum = 0x0010,
        Constructor = 0x0020,
        Method = 0x0040,
        Property = 0x0080,
        Field = 0x0100,
        Event = 0x0200,
        Interface = 0x0400,
        Parameter = 0x0800,
        Delegate = 0x1000,
        ReturnValue = 0x2000,
        GenericParameter = 0x4000
    }

    public sealed class FlagsAttribute : Attribute
    {
    }

    public struct Nullable<T> where T : struct
    {
    }

    public struct ValueTuple<T1, T2>
    {
        public T1 Item1;
        public T2 Item2;

        public ValueTuple(T1 item1, T2 item2)
        {
            Item1 = item1;
            Item2 = item2;
        }
    }

    public readonly unsafe ref struct Span<T>
    {
        internal readonly ref T _reference;
        private readonly int _length;

        public static Span<T> Empty => default;

        public int Length => _length;

        public bool IsEmpty => _length == 0;

        public Span(T[] array)
        {
            if (array == null)
            {
                this = default;
                return;
            }

            _reference = ref Unsafe.As<byte, T>(ref Unsafe.As<RawArrayData>(array).Data);
            _length = array.Length;
        }

        public Span(T[] array, int start, int length)
        {
            if (array == null)
            {
                this = default;
                return;
            }

            if ((uint)start > (uint)array.Length || (uint)length > (uint)(array.Length - start))
            {
                Internal.Runtime.CompilerHelpers.ThrowHelpers.ThrowArgumentOutOfRangeException();
            }

            _reference = ref Unsafe.Add(ref Unsafe.As<byte, T>(ref Unsafe.As<RawArrayData>(array).Data), start);
            _length = length;
        }

        public Span(void* pointer, int length)
        {
            if (length < 0)
            {
                Internal.Runtime.CompilerHelpers.ThrowHelpers.ThrowArgumentOutOfRangeException();
            }

            _reference = ref Unsafe.AsRef<T>(pointer);
            _length = length;
        }

        internal Span(ref T ptr, int length)
        {
            _reference = ref ptr;
            _length = length;
        }

        public ref T this[int index]
        {
            get
            {
                if ((uint)index >= (uint)_length)
                {
                    Internal.Runtime.CompilerHelpers.ThrowHelpers.ThrowIndexOutOfRangeException();
                }

                return ref Unsafe.Add(ref _reference, index);
            }
        }

        public ref T GetPinnableReference()
        {
            if (_length != 0)
            {
                return ref _reference;
            }

            return ref Unsafe.NullRef<T>();
        }

        public void Clear()
        {
            if (_length > 0)
            {
                SpanHelpers.ClearWithoutReferences(ref Unsafe.As<T, byte>(ref _reference), (nuint)_length * (nuint)Unsafe.SizeOf<T>());
            }
        }

        public void Fill(T value)
        {
            for (int i = 0; i < _length; i++)
            {
                Unsafe.Add(ref _reference, i) = value;
            }
        }

        public void CopyTo(Span<T> destination)
        {
            if ((uint)_length > (uint)destination._length)
            {
                Internal.Runtime.CompilerHelpers.ThrowHelpers.ThrowArgumentOutOfRangeException();
            }

            if (_length > 0)
            {
                SpanHelpers.Memmove(
                    ref Unsafe.As<T, byte>(ref destination._reference),
                    ref Unsafe.As<T, byte>(ref _reference),
                    (nuint)_length * (nuint)Unsafe.SizeOf<T>());
            }
        }

        public Span<T> Slice(int start)
        {
            if ((uint)start > (uint)_length)
            {
                Internal.Runtime.CompilerHelpers.ThrowHelpers.ThrowArgumentOutOfRangeException();
            }

            return new Span<T>(ref Unsafe.Add(ref _reference, start), _length - start);
        }

        public Span<T> Slice(int start, int length)
        {
            if ((uint)start > (uint)_length || (uint)length > (uint)(_length - start))
            {
                Internal.Runtime.CompilerHelpers.ThrowHelpers.ThrowArgumentOutOfRangeException();
            }

            return new Span<T>(ref Unsafe.Add(ref _reference, start), length);
        }

        public static implicit operator ReadOnlySpan<T>(Span<T> span)
        {
            return new ReadOnlySpan<T>(ref span._reference, span._length);
        }

        public static implicit operator Span<T>(T[] array)
        {
            return new Span<T>(array);
        }
    }

    public readonly unsafe ref struct ReadOnlySpan<T>
    {
        internal readonly ref T _reference;
        private readonly int _length;

        public static ReadOnlySpan<T> Empty => default;

        public int Length => _length;

        public bool IsEmpty => _length == 0;

        public ReadOnlySpan(T[] array)
        {
            if (array == null)
            {
                this = default;
                return;
            }

            _reference = ref Unsafe.As<byte, T>(ref Unsafe.As<RawArrayData>(array).Data);
            _length = array.Length;
        }

        public ReadOnlySpan(T[] array, int start, int length)
        {
            if (array == null)
            {
                this = default;
                return;
            }

            if ((uint)start > (uint)array.Length || (uint)length > (uint)(array.Length - start))
            {
                Internal.Runtime.CompilerHelpers.ThrowHelpers.ThrowArgumentOutOfRangeException();
            }

            _reference = ref Unsafe.Add(ref Unsafe.As<byte, T>(ref Unsafe.As<RawArrayData>(array).Data), start);
            _length = length;
        }

        public ReadOnlySpan(void* pointer, int length)
        {
            if (length < 0)
            {
                Internal.Runtime.CompilerHelpers.ThrowHelpers.ThrowArgumentOutOfRangeException();
            }

            _reference = ref Unsafe.AsRef<T>(pointer);
            _length = length;
        }

        internal ReadOnlySpan(ref T ptr, int length)
        {
            _reference = ref ptr;
            _length = length;
        }

        public ref readonly T this[int index]
        {
            get
            {
                if ((uint)index >= (uint)_length)
                {
                    Internal.Runtime.CompilerHelpers.ThrowHelpers.ThrowIndexOutOfRangeException();
                }

                return ref Unsafe.Add(ref _reference, index);
            }
        }

        public ref readonly T GetPinnableReference()
        {
            if (_length != 0)
            {
                return ref _reference;
            }

            return ref Unsafe.NullRef<T>();
        }

        public void CopyTo(Span<T> destination)
        {
            if ((uint)_length > (uint)destination.Length)
            {
                Internal.Runtime.CompilerHelpers.ThrowHelpers.ThrowArgumentOutOfRangeException();
            }

            if (_length > 0)
            {
                SpanHelpers.Memmove(
                    ref Unsafe.As<T, byte>(ref destination._reference),
                    ref Unsafe.As<T, byte>(ref _reference),
                    (nuint)_length * (nuint)Unsafe.SizeOf<T>());
            }
        }

        public ReadOnlySpan<T> Slice(int start)
        {
            if ((uint)start > (uint)_length)
            {
                Internal.Runtime.CompilerHelpers.ThrowHelpers.ThrowArgumentOutOfRangeException();
            }

            return new ReadOnlySpan<T>(ref Unsafe.Add(ref _reference, start), _length - start);
        }

        public ReadOnlySpan<T> Slice(int start, int length)
        {
            if ((uint)start > (uint)_length || (uint)length > (uint)(_length - start))
            {
                Internal.Runtime.CompilerHelpers.ThrowHelpers.ThrowArgumentOutOfRangeException();
            }

            return new ReadOnlySpan<T>(ref Unsafe.Add(ref _reference, start), length);
        }

        public static implicit operator ReadOnlySpan<T>(T[] array)
        {
            return new ReadOnlySpan<T>(array);
        }
    }

    public static class MemoryExtensions
    {
        public static ReadOnlySpan<char> AsSpan(this string text)
        {
            if (text == null)
            {
                return default;
            }

            return new ReadOnlySpan<char>(ref text._firstChar, text.Length);
        }

        public static Span<T> AsSpan<T>(this T[] array)
        {
            return new Span<T>(array);
        }

        public static Span<T> AsSpan<T>(this T[] array, int start, int length)
        {
            return new Span<T>(array, start, length);
        }

        public static unsafe bool Overlaps<T>(this Span<T> span, Span<T> other)
        {
            return Overlaps((ReadOnlySpan<T>)span, (ReadOnlySpan<T>)other);
        }

        public static unsafe bool Overlaps<T>(this ReadOnlySpan<T> span, ReadOnlySpan<T> other)
        {
            if (span.IsEmpty || other.IsEmpty)
            {
                return false;
            }

            nuint size = (nuint)Unsafe.SizeOf<T>();
            nuint aStart = (nuint)Unsafe.AsPointer(ref span._reference);
            nuint aEnd = aStart + ((nuint)span.Length * size);
            nuint bStart = (nuint)Unsafe.AsPointer(ref other._reference);
            nuint bEnd = bStart + ((nuint)other.Length * size);

            return aStart < bEnd && bStart < aEnd;
        }
    }

    public static unsafe class BitConverter
    {
        public static readonly bool IsLittleEndian = true;

        public static uint SingleToUInt32Bits(float value)
        {
            return *(uint*)&value;
        }

        public static float UInt32BitsToSingle(uint value)
        {
            return *(float*)&value;
        }
    }

    public static class GC
    {
        public static void SuppressFinalize(object obj)
        {
        }
    }

    public struct HashCode
    {
        private uint _hash;

        public void Add<T>(T value)
        {
            _hash = (_hash * 397u) ^ (value != null ? (uint)value.GetHashCode() : 0u);
        }

        public int ToHashCode()
        {
            return (int)_hash;
        }

        public static int Combine<T1, T2, T3>(T1 value1, T2 value2, T3 value3)
        {
            HashCode hc = default;
            hc.Add(value1);
            hc.Add(value2);
            hc.Add(value3);

            return hc.ToHashCode();
        }

        public static int Combine<T1, T2, T3, T4>(T1 value1, T2 value2, T3 value3, T4 value4)
        {
            HashCode hc = default;
            hc.Add(value1);
            hc.Add(value2);
            hc.Add(value3);
            hc.Add(value4);

            return hc.ToHashCode();
        }
    }

    public static class Math
    {
        public static int Min(int val1, int val2)
        {
            return val1 <= val2 ? val1 : val2;
        }

        public static int Max(int val1, int val2)
        {
            return val1 >= val2 ? val1 : val2;
        }

        public static float Clamp(float value, float min, float max)
        {
            if (value < min)
            {
                return min;
            }

            if (value > max)
            {
                return max;
            }

            return value;
        }

        internal static int ConvertToInt32Checked(double value) => (int)value;
        internal static int ConvertToInt32Checked(float value) => (int)value;
        internal static uint ConvertToUInt32Checked(double value) => (uint)value;
        internal static uint ConvertToUInt32Checked(float value) => (uint)value;
        internal static long ConvertToInt64Checked(double value) => (long)value;
        internal static long ConvertToInt64Checked(float value) => (long)value;
        internal static ulong ConvertToUInt64Checked(double value) => (ulong)value;
        internal static ulong ConvertToUInt64Checked(float value) => (ulong)value;

        internal static int MultiplyChecked(int a, int b) => unchecked(a * b);
        internal static uint MultiplyChecked(uint a, uint b) => unchecked(a * b);
        internal static long MultiplyChecked(long a, long b) => unchecked(a * b);
        internal static ulong MultiplyChecked(ulong a, ulong b) => unchecked(a * b);
    }

    public static class MathF
    {
        public const float PI = 3.14159265358979323846f;
        private const float TwoPi = 6.28318530717958647692f;
        private const float HalfPi = 1.57079632679489661923f;

        public static float Abs(float x)
        {
            return x < 0.0f ? -x : x;
        }

        public static float Sqrt(float x)
        {
            if (x <= 0.0f)
            {
                return 0.0f;
            }

            uint bits = BitConverter.SingleToUInt32Bits(x);
            bits = (bits >> 1) + 0x1FC00000u;
            float g = BitConverter.UInt32BitsToSingle(bits);

            g = 0.5f * (g + (x / g));
            g = 0.5f * (g + (x / g));
            g = 0.5f * (g + (x / g));
            g = 0.5f * (g + (x / g));

            return g;
        }

        public static (float Sin, float Cos) SinCos(float x)
        {
            int k = (int)(x / TwoPi);
            float r = x - (k * TwoPi);

            if (r > PI)
            {
                r -= TwoPi;
            }
            else if (r < -PI)
            {
                r += TwoPi;
            }

            float cosSign = 1.0f;

            if (r > HalfPi)
            {
                r = PI - r;
                cosSign = -1.0f;
            }
            else if (r < -HalfPi)
            {
                r = -PI - r;
                cosSign = -1.0f;
            }

            float r2 = r * r;
            float sin = r * (1.0f + (r2 * (-0.16666667f + (r2 * (0.008333331f + (r2 * -0.00019840874f))))));
            float cos = cosSign * (1.0f + (r2 * (-0.5f + (r2 * (0.041666668f + (r2 * -0.0013888397f))))));

            return (sin, cos);
        }

        public static float Tan(float x)
        {
            (float s, float c) = SinCos(x);

            return s / c;
        }
    }

    public class Type : Object
    {
        public static Type GetTypeFromHandle(RuntimeTypeHandle handle)
        {
            return null;
        }
    }

    internal class RuntimeType : Type
    {
    }

    public sealed class ParamArrayAttribute : Attribute
    {
    }

    internal static unsafe class Buffer
    {
        internal static void BulkMoveWithWriteBarrier(ref byte destination, ref byte source, nuint byteCount)
        {
            SpanHelpers.Memmove(ref destination, ref source, byteCount);
        }
    }

    internal static unsafe class SpanHelpers
    {
        internal static void ClearWithoutReferences(ref byte b, nuint byteLength)
        {
            fixed (byte* ptr = &b)
            {
                for (nuint i = 0; i < byteLength; i++)
                {
                    ptr[i] = 0;
                }
            }
        }

        internal static void ClearWithReferences(ref IntPtr ip, nuint pointerSizeLength)
        {
            fixed (IntPtr* ptr = &ip)
            {
                for (nuint i = 0; i < pointerSizeLength; i++)
                {
                    ptr[i] = default;
                }
            }
        }

        internal static void Fill(ref byte b, nuint byteLength, byte value)
        {
            fixed (byte* ptr = &b)
            {
                for (nuint i = 0; i < byteLength; i++)
                {
                    ptr[i] = value;
                }
            }
        }

        internal static void Memmove(ref byte dest, ref byte src, nuint len)
        {
            fixed (byte* dstPtr = &dest)
            fixed (byte* srcPtr = &src)
            {
                if (dstPtr < srcPtr)
                {
                    for (nuint i = 0; i < len; i++)
                    {
                        dstPtr[i] = srcPtr[i];
                    }
                }
                else
                {
                    for (nuint i = len; i > 0; i--)
                    {
                        dstPtr[i - 1] = srcPtr[i - 1];
                    }
                }
            }
        }
    }
}

namespace System.IO
{
    public class IOException : SystemException
    {
        public IOException()
        {
        }

        public IOException(string message)
            : base(message)
        {
        }
    }
}

namespace System.Numerics
{
    public static class BitOperations
    {
        public static int TrailingZeroCount(int value)
        {
            return TrailingZeroCount((uint)value);
        }

        public static int TrailingZeroCount(uint value)
        {
            if (value == 0u)
            {
                return 32;
            }

            int count = 0;

            while ((value & 1u) == 0u)
            {
                value >>= 1;
                count++;
            }

            return count;
        }
    }
}

namespace System.Text
{
    public class Encoding
    {
        private static Encoding s_utf8;

        public static Encoding UTF8 => s_utf8 ?? (s_utf8 = new Encoding());

        public virtual int GetByteCount(string s)
        {
            if (s == null)
            {
                return 0;
            }

            int count = 0;

            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];

                if (c < 0x80)
                {
                    count += 1;
                }
                else if (c < 0x800)
                {
                    count += 2;
                }
                else
                {
                    count += 3;
                }
            }

            return count;
        }

        public virtual int GetBytes(ReadOnlySpan<char> chars, Span<byte> bytes)
        {
            int pos = 0;

            for (int i = 0; i < chars.Length; i++)
            {
                char c = chars[i];

                if (c < 0x80)
                {
                    bytes[pos++] = (byte)c;
                }
                else if (c < 0x800)
                {
                    bytes[pos++] = (byte)(0xC0 | (c >> 6));
                    bytes[pos++] = (byte)(0x80 | (c & 0x3F));
                }
                else
                {
                    bytes[pos++] = (byte)(0xE0 | (c >> 12));
                    bytes[pos++] = (byte)(0x80 | ((c >> 6) & 0x3F));
                    bytes[pos++] = (byte)(0x80 | (c & 0x3F));
                }
            }

            return pos;
        }
    }
}

namespace System.Threading
{
    public static class Volatile
    {
        public static int Read(ref int location)
        {
            return location;
        }

        public static void Write(ref int location, int value)
        {
            location = value;
        }
    }
}

namespace System.Diagnostics
{
    public sealed class DebuggableAttribute : Attribute
    {
        [Flags]
        public enum DebuggingModes
        {
            None = 0,
            Default = 1,
            IgnoreSymbolStoreSequencePoints = 2,
            EnableEditAndContinue = 4,
            DisableOptimizations = 256
        }

        public DebuggableAttribute(bool isJITTrackingEnabled, bool isJITOptimizerDisabled)
        {
        }

        public DebuggableAttribute(DebuggingModes modes)
        {
        }
    }
}

namespace System.Reflection
{
    public sealed class AssemblyCompanyAttribute : Attribute
    {
        public AssemblyCompanyAttribute(string company) { }
    }

    public sealed class AssemblyConfigurationAttribute : Attribute
    {
        public AssemblyConfigurationAttribute(string configuration) { }
    }

    public sealed class AssemblyDescriptionAttribute : Attribute
    {
        public AssemblyDescriptionAttribute(string description) { }
    }

    public sealed class AssemblyFileVersionAttribute : Attribute
    {
        public AssemblyFileVersionAttribute(string version) { }
    }

    public sealed class AssemblyInformationalVersionAttribute : Attribute
    {
        public AssemblyInformationalVersionAttribute(string informationalVersion) { }
    }

    public sealed class AssemblyProductAttribute : Attribute
    {
        public AssemblyProductAttribute(string product) { }
    }

    public sealed class AssemblyTitleAttribute : Attribute
    {
        public AssemblyTitleAttribute(string title) { }
    }

    public sealed class DefaultMemberAttribute : Attribute
    {
        public string MemberName { get; }

        public DefaultMemberAttribute(string memberName)
        {
            MemberName = memberName;
        }
    }
}

namespace System.Runtime.Versioning
{
    public sealed class TargetFrameworkAttribute : Attribute
    {
        public string FrameworkDisplayName { get; set; }

        public TargetFrameworkAttribute(string frameworkName) { }
    }
}

namespace System.Security
{
    public sealed class UnverifiableCodeAttribute : Attribute
    {
    }
}

namespace System.Security.Permissions
{
    public enum SecurityAction
    {
        Demand = 2,
        Assert = 3,
        Deny = 4,
        PermitOnly = 5,
        LinkDemand = 6,
        InheritanceDemand = 7,
        RequestMinimum = 8,
        RequestOptional = 9,
        RequestRefuse = 10
    }

    public sealed class SecurityPermissionAttribute : Attribute
    {
        public bool SkipVerification { get; set; }

        public SecurityPermissionAttribute(SecurityAction action) { }
    }
}

namespace System.Runtime.InteropServices
{
    public enum LayoutKind
    {
        Sequential = 0,
        Explicit = 2,
        Auto = 3
    }

    public enum GCHandleType
    {
        Weak = 0,
        WeakTrackResurrection = 1,
        Normal = 2,
        Pinned = 3
    }

    public enum UnmanagedType
    {
        Bool = 2,
        I1 = 3,
        U1 = 4,
        I2 = 5,
        U2 = 6,
        I4 = 7,
        U4 = 8,
        I8 = 9,
        U8 = 10,
        R4 = 11,
        R8 = 12,
        LPStr = 20,
        LPWStr = 21,
        LPUTF8Str = 48
    }

    public unsafe struct GCHandle
    {
        private IntPtr _value;

        public bool IsAllocated => _value != IntPtr.Zero;

        public object Target
        {
            get
            {
                if (_value == IntPtr.Zero)
                {
                    return null;
                }

                IntPtr raw = _value;

                return Unsafe.As<IntPtr, object>(ref raw);
            }
        }

        public static GCHandle Alloc(object value, GCHandleType type)
        {
            GCHandle handle = default;

            if (value != null)
            {
                handle._value = Unsafe.As<object, IntPtr>(ref value);
            }

            return handle;
        }

        public IntPtr AddrOfPinnedObject()
        {
            if (_value == IntPtr.Zero)
            {
                return IntPtr.Zero;
            }

            /* 32-bit NativeAOT 1D array layout: [4B MethodTable*][4B Length][Element0...] */
            return (IntPtr)((byte*)(void*)_value + 8);
        }

        public void Free()
        {
            _value = IntPtr.Zero;
        }
    }

    public sealed class StructLayoutAttribute : Attribute
    {
        public int Pack;
        public int Size;

        public StructLayoutAttribute(LayoutKind layoutKind)
        {
        }
    }

    public sealed class DllImportAttribute : Attribute
    {
        public string EntryPoint;
        public bool ExactSpelling;

        public DllImportAttribute(string dllName)
        {
        }
    }

    public sealed class UnmanagedCallersOnlyAttribute : Attribute
    {
        public Type[] CallConvs;
        public string EntryPoint;
    }

    public sealed class InAttribute : Attribute
    {
    }

    public sealed class OutAttribute : Attribute
    {
    }
}

namespace System.Runtime.CompilerServices
{
    public sealed class CallConvCdecl
    {
    }

    public sealed class CompilationRelaxationsAttribute : Attribute
    {
        public CompilationRelaxationsAttribute(int relaxations) { }
    }

    public sealed class CompilerGeneratedAttribute : Attribute
    {
    }

    public sealed class ExtensionAttribute : Attribute
    {
    }

    public static class RuntimeFeature
    {
        public const string ByRefFields = nameof(ByRefFields);
    }

    public sealed class TupleElementNamesAttribute : Attribute
    {
        public TupleElementNamesAttribute(string[] transformNames)
        {
        }
    }

    public sealed class FixedBufferAttribute : Attribute
    {
        public FixedBufferAttribute(Type elementType, int length) { }
    }

    public sealed class IndexerNameAttribute : Attribute
    {
        public IndexerNameAttribute(string indexerName) { }
    }

    public sealed class InternalsVisibleToAttribute : Attribute
    {
        public InternalsVisibleToAttribute(string assemblyName) { }
    }

    internal sealed class IntrinsicAttribute : Attribute
    {
    }

    public sealed class IsByRefLikeAttribute : Attribute
    {
    }

    public static class IsExternalInit
    {
    }

    public sealed class IsReadOnlyAttribute : Attribute
    {
    }

    public sealed class IsUnmanagedAttribute : Attribute
    {
    }

    public sealed class IsVolatile
    {
    }

    public sealed class NullableAttribute : Attribute
    {
        public NullableAttribute(byte b) { }
        public NullableAttribute(byte[] b) { }
    }

    public sealed class NullableContextAttribute : Attribute
    {
        public NullableContextAttribute(byte b) { }
    }

    public sealed class RefSafetyRulesAttribute : Attribute
    {
        public RefSafetyRulesAttribute(int version) { }
    }

    public sealed class RuntimeCompatibilityAttribute : Attribute
    {
        public bool WrapNonExceptionThrows { get; set; }
    }

    public sealed class RuntimeHelpers
    {
    }

    [AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true, Inherited = false)]
    public sealed class TypeForwardedToAttribute : Attribute
    {
        public TypeForwardedToAttribute(Type destination) { }
    }

    public sealed class UnsafeValueTypeAttribute : Attribute
    {
    }

    public static unsafe class Unsafe
    {
        [Intrinsic]
        public static extern ref T Add<T>(ref T source, int elementOffset);

        [Intrinsic]
        public static extern T As<T>(object value) where T : class;

        [Intrinsic]
        public static extern ref TTo As<TFrom, TTo>(ref TFrom source);

        [Intrinsic]
        public static extern void* AsPointer<T>(ref T value);

        [Intrinsic]
        public static extern ref T AsRef<T>(void* source);

        [Intrinsic]
        public static extern ref T NullRef<T>();

        [Intrinsic]
        public static extern int SizeOf<T>();
    }

    public unsafe ref struct DefaultInterpolatedStringHandler
    {
        private char[] _buffer;
        private int _pos;

        public DefaultInterpolatedStringHandler(int literalLength, int formattedCount)
        {
            int cap = literalLength + (formattedCount * 16);

            if (cap < 32)
            {
                cap = 32;
            }

            _buffer = new char[cap];
            _pos = 0;
        }

        public void AppendLiteral(string value)
        {
            if (value == null)
            {
                return;
            }

            EnsureCapacity(value.Length);

            for (int i = 0; i < value.Length; i++)
            {
                _buffer[_pos++] = value[i];
            }
        }

        public void AppendFormatted(string value)
        {
            AppendLiteral(value);
        }

        public void AppendFormatted(int value)
        {
            AppendInt64(value);
        }

        public void AppendFormatted(uint value, string format = null)
        {
            AppendUInt64(value, format);
        }

        public void AppendFormatted(long value)
        {
            AppendInt64(value);
        }

        public void AppendFormatted(ulong value, string format = null)
        {
            AppendUInt64(value, format);
        }

        public void AppendFormatted(float value, string format = null)
        {
            AppendSingle(value, format);
        }

        public void AppendFormatted<T>(T value)
        {
            AppendFormatted(value, null);
        }

        public void AppendFormatted<T>(T value, string format)
        {
            if (value is int intVal)
            {
                AppendInt64(intVal);
                return;
            }

            if (value is uint uintVal)
            {
                AppendUInt64(uintVal, format);
                return;
            }

            if (value is long longVal)
            {
                AppendInt64(longVal);
                return;
            }

            if (value is ulong ulongVal)
            {
                AppendUInt64(ulongVal, format);
                return;
            }

            if (value is float floatVal)
            {
                AppendSingle(floatVal, format);
                return;
            }

            if (value is string strVal)
            {
                AppendLiteral(strVal);
                return;
            }

            if (value != null)
            {
                AppendLiteral(value.ToString());
            }
        }

        public string ToStringAndClear()
        {
            if (_pos == 0)
            {
                return string.Empty;
            }

            string result = string.FastAllocateString(_pos);
            fixed (char* dst = &result._firstChar)
            {
                for (int i = 0; i < _pos; i++)
                {
                    dst[i] = _buffer[i];
                }
            }

            _pos = 0;

            return result;
        }

        private void AppendChar(char c)
        {
            EnsureCapacity(1);
            _buffer[_pos++] = c;
        }

        private void AppendInt64(long value)
        {
            if (value < 0)
            {
                AppendChar('-');
                AppendUInt64((ulong)(-(value + 1)) + 1ul, null);
                return;
            }

            AppendUInt64((ulong)value, null);
        }

        private void AppendSingle(float value, string format)
        {
            if (!float.IsFinite(value))
            {
                AppendLiteral("NaN");
                return;
            }

            if (value < 0.0f)
            {
                AppendChar('-');
                value = -value;
            }

            int decimals = 2;

            if (format != null && format.Length == 2 && (format[0] == 'F' || format[0] == 'f'))
            {
                int d = format[1] - '0';

                if (d >= 0 && d <= 6)
                {
                    decimals = d;
                }
            }

            uint scale = 1u;

            for (int i = 0; i < decimals; i++)
            {
                scale *= 10u;
            }

            ulong scaled = (ulong)((value * scale) + 0.5f);
            ulong whole = scaled / scale;
            ulong frac = scaled % scale;

            AppendUInt64(whole, null);

            if (decimals > 0)
            {
                AppendChar('.');
                char* digits = stackalloc char[8];

                for (int i = decimals - 1; i >= 0; i--)
                {
                    digits[i] = (char)('0' + (frac % 10ul));
                    frac /= 10ul;
                }

                for (int i = 0; i < decimals; i++)
                {
                    AppendChar(digits[i]);
                }
            }
        }

        private void AppendUInt64(ulong value, string format)
        {
            bool hex = format != null && format.Length > 0 && (format[0] == 'X' || format[0] == 'x');
            char* tmp = stackalloc char[24];
            int count = 0;

            if (hex)
            {
                char hexBase = format[0] == 'x' ? 'a' : 'A';

                if (value == 0ul)
                {
                    tmp[count++] = '0';
                }
                else
                {
                    while (value > 0ul)
                    {
                        uint nibble = (uint)(value & 0xFul);
                        tmp[count++] = nibble < 10u ? (char)('0' + nibble) : (char)(hexBase + (nibble - 10u));
                        value >>= 4;
                    }
                }
            }
            else if (value == 0ul)
            {
                tmp[count++] = '0';
            }
            else
            {
                while (value > 0ul)
                {
                    tmp[count++] = (char)('0' + (value % 10ul));
                    value /= 10ul;
                }
            }

            EnsureCapacity(count);

            for (int i = count - 1; i >= 0; i--)
            {
                _buffer[_pos++] = tmp[i];
            }
        }

        private void EnsureCapacity(int additional)
        {
            if (_pos + additional <= _buffer.Length)
            {
                return;
            }

            int nextLen = _buffer.Length * 2;

            while (nextLen < _pos + additional)
            {
                nextLen *= 2;
            }

            char[] grown = new char[nextLen];

            for (int i = 0; i < _pos; i++)
            {
                grown[i] = _buffer[i];
            }

            _buffer = grown;
        }
    }
}

namespace System.Runtime
{
    public sealed class RuntimeExportAttribute : Attribute
    {
        public RuntimeExportAttribute(string entry)
        {
        }
    }

    internal static class PreciseVirtualUnwindInfo
    {
        private static nuint GetUnwindInfoViaAbsoluteValueLimit()
        {
            return 0;
        }
    }

    internal static unsafe class RuntimeExports
    {
        internal static object RhBox(Internal.Runtime.MethodTable* pMT, ref byte data)
        {
            void* raw = ZeroPsp_Box(pMT, Unsafe.AsPointer(ref data));

            return Unsafe.As<IntPtr, object>(ref *(IntPtr*)&raw);
        }

        internal static object RhBoxAny(ref byte data, Internal.Runtime.MethodTable* pMT)
        {
            return RhBox(pMT, ref data);
        }

        internal static void RhUnbox(object obj, ref byte data, Internal.Runtime.MethodTable* pMT)
        {
            if (obj == null)
            {
                return;
            }

            void* objPtr = *(void**)Unsafe.AsPointer(ref obj);
            uint size = pMT != null && pMT->_uBaseSize > 8u ? pMT->_uBaseSize - 8u : 4u;
            SpanHelpers.Memmove(ref data, ref Unsafe.AsRef<byte>((byte*)objPtr + 4), size);
        }

        internal static void RhUnboxNullable(ref byte data, Internal.Runtime.MethodTable* pMT, object obj)
        {
            if (obj == null)
            {
                data = 0;
                return;
            }

            data = 1;
            RhUnbox(obj, ref Unsafe.Add(ref data, 1), pMT);
        }

        internal static ref byte RhUnbox2(Internal.Runtime.MethodTable* pMT, object obj)
        {
            void* objPtr = *(void**)Unsafe.AsPointer(ref obj);

            return ref Unsafe.AsRef<byte>((byte*)objPtr + 4);
        }

        internal static void RhpFallbackFailFast()
        {
            while (true)
            {
            }
        }

        [DllImport("__Internal", EntryPoint = "ZeroPsp_Box")]
        private static extern void* ZeroPsp_Box(void* mt, void* data);
    }

    internal static unsafe class TypeCast
    {
        internal static void* CheckCastAny(void* pTargetType, object obj)
        {
            return obj != null ? *(void**)Unsafe.AsPointer(ref obj) : null;
        }

        internal static void* CheckCastClass(void* pTargetType, object obj)
        {
            return obj != null ? *(void**)Unsafe.AsPointer(ref obj) : null;
        }

        internal static void* CheckCastClassSpecial(void* pTargetType, object obj, bool throwIfNotFound)
        {
            return obj != null ? *(void**)Unsafe.AsPointer(ref obj) : null;
        }

        internal static void* CheckCastInterface(void* pTargetType, object obj)
        {
            return obj != null ? *(void**)Unsafe.AsPointer(ref obj) : null;
        }

        internal static void* IsInstanceOfAny(void* pTargetType, object obj)
        {
            if (obj == null)
            {
                return null;
            }

            void* objPtr = *(void**)Unsafe.AsPointer(ref obj);

            return *(void**)objPtr == pTargetType ? objPtr : null;
        }

        internal static void* IsInstanceOfClass(void* pTargetType, object obj)
        {
            if (obj == null)
            {
                return null;
            }

            void* objPtr = *(void**)Unsafe.AsPointer(ref obj);

            return *(void**)objPtr == pTargetType ? objPtr : null;
        }

        internal static bool IsInstanceOfException(void* pTargetType, object obj)
        {
            return false;
        }

        internal static void* IsInstanceOfInterface(void* pTargetType, object obj)
        {
            return obj != null ? *(void**)Unsafe.AsPointer(ref obj) : null;
        }

        internal static void* LdelemaRef(Array array, nint index, void* type)
        {
            return null;
        }

        internal static void StelemRef(Array array, nint index, object obj)
        {
            if (array == null)
            {
                return;
            }

            ref IntPtr elem = ref Unsafe.Add(ref Unsafe.As<byte, IntPtr>(ref Unsafe.As<RawArrayData>(array).Data), (int)index);
            elem = Unsafe.As<object, IntPtr>(ref obj);
        }
    }
}

namespace Internal.Runtime
{
    internal struct MethodTable
    {
        internal uint _uFlags;
        internal uint _uBaseSize;

        internal MethodTable(uint flags, uint baseSize)
        {
            _uFlags = flags;
            _uBaseSize = baseSize;
        }
    }
}

namespace Internal.Runtime.CompilerHelpers
{
    internal static unsafe class LdTokenHelpers
    {
        internal static System.RuntimeTypeHandle GetRuntimeTypeHandle(System.IntPtr pMT)
        {
            return default;
        }
    }

    internal static class StartupCodeHelpers
    {
        internal static void RunModuleInitializers()
        {
        }
    }

    // ilc calls these helpers for faults it detects in compiled code (null dereference, failed bounds or cast checks,
    // and members or types missing from ZeroPsp.CoreLib). Each one throws, so zeropsp_rt.c reports the message on
    // stderr and exits instead of the application hanging silently.
    internal static class ThrowHelpers
    {
        internal static void ThrowArgumentOutOfRangeException()
        {
            throw new ArgumentOutOfRangeException(null, "Specified argument was out of the range of valid values.");
        }

        internal static void ThrowArrayTypeMismatchException()
        {
            throw new ArrayTypeMismatchException("Attempted to access an element as a type incompatible with the array.");
        }

        internal static void ThrowDivideByZeroException()
        {
            throw new DivideByZeroException("Attempted to divide by zero.");
        }

        internal static void ThrowFileNotFoundException(int id, string fileName)
        {
            throw new InvalidProgramException(string.Concat("The compiled code references a missing file: ", fileName, "."));
        }

        internal static void ThrowIndexOutOfRangeException()
        {
            throw new IndexOutOfRangeException("Index was outside the bounds of the array.");
        }

        internal static void ThrowInvalidCastException()
        {
            throw new InvalidCastException("Specified cast is not valid.");
        }

        internal static void ThrowInvalidProgramException(int id)
        {
            throw new InvalidProgramException("The compiler detected an invalid program.");
        }

        internal static void ThrowInvalidProgramExceptionWithArgument(int id, string methodName)
        {
            throw new InvalidProgramException(string.Concat("The compiler detected an invalid program in ", methodName, "."));
        }

        internal static void ThrowMissingFieldException(int id, string fieldName)
        {
            throw new InvalidProgramException(string.Concat("The compiled code references a field that ZeroPsp.CoreLib does not provide: ", fieldName, "."));
        }

        internal static void ThrowMissingMethodException(int id, string methodName)
        {
            throw new InvalidProgramException(string.Concat("The compiled code references a method that ZeroPsp.CoreLib does not provide: ", methodName, "."));
        }

        internal static void ThrowNotImplementedException()
        {
            throw new NotImplementedException("The method or operation is not implemented.");
        }

        internal static void ThrowNullReferenceException()
        {
            throw new NullReferenceException("Object reference not set to an instance of an object.");
        }

        internal static void ThrowOverflowException()
        {
            throw new OverflowException("Arithmetic operation resulted in an overflow.");
        }

        internal static void ThrowPlatformNotSupportedException()
        {
            throw new PlatformNotSupportedException("Operation is not supported on this platform.");
        }

        internal static void ThrowTypeLoadException(int id, string className, string typeName)
        {
            throw new InvalidProgramException(string.Concat("The compiled code references a type that ZeroPsp.CoreLib does not provide: ", className, "."));
        }
    }
}
