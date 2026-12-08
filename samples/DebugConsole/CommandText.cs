using System;

namespace DebugConsole
{
    /// <summary>
    /// Zero-allocation ASCII parsing and span formatting helpers compatible with <c>ZeroPsp.CoreLib</c>.
    /// </summary>
    /// <remarks>
    /// Operates directly on <see cref="Span{T}"/> and <see cref="ReadOnlySpan{T}"/> without allocating managed strings or calling BCL methods unavailable in Zero C# mode.
    /// </remarks>
    public static class CommandText
    {
        #region Public Methods

        /// <summary>
        /// Appends a single character to <paramref name="destination"/> when capacity permits.
        /// </summary>
        /// <param name="destination">Target character buffer.</param>
        /// <param name="position">Current write position, updated on success.</param>
        /// <param name="ch">Character to append.</param>
        /// <remarks>
        /// Silently truncates if <paramref name="position"/> has reached the end of <paramref name="destination"/>.
        /// </remarks>
        public static void AppendChar(Span<char> destination, ref int position, char ch)
        {
            if (position < destination.Length)
            {
                destination[position] = ch;
                position++;
            }
        }

        /// <summary>
        /// Appends a finite single-precision floating-point number with fixed decimal places to <paramref name="destination"/>.
        /// </summary>
        /// <param name="destination">Target character buffer.</param>
        /// <param name="position">Current write position, updated in place.</param>
        /// <param name="value">Floating-point value to format.</param>
        /// <param name="decimals">Number of fractional digits (<c>0..4</c>).</param>
        /// <remarks>
        /// Uses integer rounding without culture dependencies or heap allocations.
        /// </remarks>
        public static void AppendFloatFixed(Span<char> destination, ref int position, float value, int decimals = 2)
        {
            if (!float.IsFinite(value))
            {
                AppendText(destination, ref position, "NaN");

                return;
            }

            int clampedDecimals = Math.Min(Math.Max(decimals, 0), 4);

            if (value < 0.0f)
            {
                AppendChar(destination, ref position, '-');
                value = -value;
            }

            uint scale = 1u;

            for (int i = 0; i < clampedDecimals; i++)
            {
                scale *= 10u;
            }

            ulong scaled = (ulong)((value * scale) + 0.5f);
            ulong whole = scaled / scale;
            ulong frac = scaled % scale;

            AppendUInt64(destination, ref position, whole);

            if (clampedDecimals > 0)
            {
                AppendChar(destination, ref position, '.');
                Span<char> digits = stackalloc char[4];

                for (int i = clampedDecimals - 1; i >= 0; i--)
                {
                    digits[i] = (char)('0' + (int)(frac % 10uL));
                    frac /= 10uL;
                }

                for (int i = 0; i < clampedDecimals; i++)
                {
                    AppendChar(destination, ref position, digits[i]);
                }
            }
        }

        /// <summary>
        /// Appends a signed 32-bit decimal integer to <paramref name="destination"/>.
        /// </summary>
        /// <param name="destination">Target character buffer.</param>
        /// <param name="position">Current write position, updated in place.</param>
        /// <param name="value">Integer value to format.</param>
        /// <remarks>
        /// Handles <see cref="int.MinValue"/> safely via unsigned conversion.
        /// </remarks>
        public static void AppendInt32(Span<char> destination, ref int position, int value)
        {
            if (value < 0)
            {
                AppendChar(destination, ref position, '-');
                ulong magnitude = (ulong)(-(value + 1)) + 1uL;
                AppendUInt64(destination, ref position, magnitude);

                return;
            }

            AppendUInt64(destination, ref position, (ulong)value);
        }

        /// <summary>
        /// Appends a PSP <c>0xAABBGGRR</c> color formatted as uppercase <c>#RRGGBB</c>.
        /// </summary>
        /// <param name="destination">Target character buffer.</param>
        /// <param name="position">Current write position, updated in place.</param>
        /// <param name="abgrColor">32-bit PSP ABGR color.</param>
        /// <remarks>
        /// Converts from PSP little-endian ABGR channel order to human-readable RGB hex.
        /// </remarks>
        public static void AppendRgbHex(Span<char> destination, ref int position, uint abgrColor)
        {
            byte r = (byte)(abgrColor & 0xFFu);
            byte g = (byte)((abgrColor >> 8) & 0xFFu);
            byte b = (byte)((abgrColor >> 16) & 0xFFu);

            AppendChar(destination, ref position, '#');
            AppendHexByte(destination, ref position, r);
            AppendHexByte(destination, ref position, g);
            AppendHexByte(destination, ref position, b);
        }

        /// <summary>
        /// Appends a character span to <paramref name="destination"/>, truncating cleanly at buffer capacity.
        /// </summary>
        /// <param name="destination">Target character buffer.</param>
        /// <param name="position">Current write position, updated in place.</param>
        /// <param name="text">Source text to append.</param>
        /// <remarks>
        /// Never throws when <paramref name="text"/> exceeds remaining buffer capacity.
        /// </remarks>
        public static void AppendText(Span<char> destination, ref int position, ReadOnlySpan<char> text)
        {
            int available = destination.Length - position;

            if (available <= 0 || text.IsEmpty)
            {
                return;
            }

            int count = Math.Min(available, text.Length);
            text.Slice(0, count).CopyTo(destination.Slice(position, count));
            position += count;
        }

        /// <summary>
        /// Appends an unsigned 64-bit decimal integer to <paramref name="destination"/>.
        /// </summary>
        /// <param name="destination">Target character buffer.</param>
        /// <param name="position">Current write position, updated in place.</param>
        /// <param name="value">Unsigned value to format.</param>
        /// <remarks>
        /// Uses a stack-allocated digit buffer for zero heap allocation.
        /// </remarks>
        public static void AppendUInt64(Span<char> destination, ref int position, ulong value)
        {
            Span<char> digits = stackalloc char[20];
            int count = 0;

            if (value == 0uL)
            {
                digits[count] = '0';
                count++;
            }
            else
            {
                while (value > 0uL)
                {
                    digits[count] = (char)('0' + (int)(value % 10uL));
                    value /= 10uL;
                    count++;
                }
            }

            for (int i = count - 1; i >= 0; i--)
            {
                AppendChar(destination, ref position, digits[i]);
            }
        }

        /// <summary>
        /// Performs ASCII case-insensitive equality comparison between two character spans.
        /// </summary>
        /// <param name="left">First character sequence.</param>
        /// <param name="right">Second character sequence.</param>
        /// <returns>
        /// <see langword="true"/> if both spans have the same length and match ASCII case-insensitively; otherwise, <see langword="false"/>.
        /// </returns>
        /// <remarks>
        /// Avoids <see cref="string"/> equality helpers not present in <c>ZeroPsp.CoreLib</c>.
        /// </remarks>
        public static bool EqualsIgnoreCase(ReadOnlySpan<char> left, ReadOnlySpan<char> right)
        {
            if (left.Length != right.Length)
            {
                return false;
            }

            for (int i = 0; i < left.Length; i++)
            {
                if (ToLowerAscii(left[i]) != ToLowerAscii(right[i]))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Extracts the next whitespace-delimited token from <paramref name="remaining"/> and advances the slice past it.
        /// </summary>
        /// <param name="remaining">Input span updated to point to the unparsed suffix.</param>
        /// <returns>
        /// The next non-empty token, or <see cref="ReadOnlySpan{T}.Empty"/> if no tokens remain.
        /// </returns>
        /// <remarks>
        /// Trims leading whitespace before reading the token and trims whitespace immediately following it.
        /// </remarks>
        public static ReadOnlySpan<char> ReadNextToken(ref ReadOnlySpan<char> remaining)
        {
            remaining = TrimStart(remaining);

            if (remaining.IsEmpty)
            {
                return ReadOnlySpan<char>.Empty;
            }

            int end = 0;

            while (end < remaining.Length && !char.IsWhiteSpace(remaining[end]))
            {
                end++;
            }

            ReadOnlySpan<char> token = remaining.Slice(0, end);
            remaining = TrimStart(remaining.Slice(end));

            return token;
        }

        /// <summary>
        /// Trims leading and trailing whitespace characters from <paramref name="text"/>.
        /// </summary>
        /// <param name="text">Input span to trim.</param>
        /// <returns>
        /// Trimmed slice of <paramref name="text"/>.
        /// </returns>
        /// <remarks>
        /// Returns <see cref="ReadOnlySpan{T}.Empty"/> when <paramref name="text"/> contains only whitespace.
        /// </remarks>
        public static ReadOnlySpan<char> Trim(ReadOnlySpan<char> text)
        {
            int start = 0;

            while (start < text.Length && char.IsWhiteSpace(text[start]))
            {
                start++;
            }

            int end = text.Length;

            while (end > start && char.IsWhiteSpace(text[end - 1]))
            {
                end--;
            }

            return text.Slice(start, end - start);
        }

        /// <summary>
        /// Parses an optional-sign decimal floating-point number (for example <c>1.5</c>, <c>-2</c>, or <c>.25</c>).
        /// </summary>
        /// <param name="text">Input numeric token.</param>
        /// <param name="value">Receives the parsed finite float on success; otherwise <c>0</c>.</param>
        /// <returns>
        /// <see langword="true"/> when <paramref name="text"/> is a valid finite decimal number; otherwise, <see langword="false"/>.
        /// </returns>
        /// <remarks>
        /// Rejects empty tokens, multiple decimal points, non-digit characters, and non-finite magnitudes.
        /// </remarks>
        public static bool TryParseFloat(ReadOnlySpan<char> text, out float value)
        {
            value = 0.0f;
            ReadOnlySpan<char> trimmed = Trim(text);

            if (trimmed.IsEmpty)
            {
                return false;
            }

            int index = 0;
            bool negative = false;

            if (trimmed[0] == '-')
            {
                negative = true;
                index = 1;
            }
            else if (trimmed[0] == '+')
            {
                index = 1;
            }

            if (index >= trimmed.Length)
            {
                return false;
            }

            double integerPart = 0.0;
            double fractionalPart = 0.0;
            double fractionalScale = 0.1;
            bool seenDigit = false;
            bool seenDot = false;

            for (; index < trimmed.Length; index++)
            {
                char ch = trimmed[index];

                if (ch == '.')
                {
                    if (seenDot)
                    {
                        return false;
                    }

                    seenDot = true;

                    continue;
                }

                if (ch is < '0' or > '9')
                {
                    return false;
                }

                int digit = ch - '0';
                seenDigit = true;

                if (!seenDot)
                {
                    integerPart = (integerPart * 10.0) + digit;
                }
                else
                {
                    fractionalPart += digit * fractionalScale;
                    fractionalScale *= 0.1;
                }
            }

            if (!seenDigit)
            {
                return false;
            }

            float parsed = (float)(integerPart + fractionalPart);

            if (!float.IsFinite(parsed))
            {
                return false;
            }

            value = negative ? -parsed : parsed;

            return true;
        }

        /// <summary>
        /// Parses a 6-digit RGB hexadecimal color (<c>#RRGGBB</c> or <c>0xRRGGBB</c>) into PSP <c>0xFFBBGGRR</c> format.
        /// </summary>
        /// <param name="text">Hexadecimal color token.</param>
        /// <param name="abgrColor">Receives the opaque PSP ABGR color on success.</param>
        /// <returns>
        /// <see langword="true"/> when <paramref name="text"/> is a valid 6-digit RGB hex color; otherwise, <see langword="false"/>.
        /// </returns>
        /// <remarks>
        /// Sets the alpha channel to <c>0xFF</c> and swaps red and blue bytes to match PSP GE <c>Psm8888</c>.
        /// </remarks>
        public static bool TryParseHexRgb(ReadOnlySpan<char> text, out uint abgrColor)
        {
            abgrColor = 0u;
            ReadOnlySpan<char> digits = Trim(text);

            if (digits.Length == 7 && digits[0] == '#')
            {
                digits = digits.Slice(1);
            }
            else if (digits.Length == 8 && digits[0] == '0' && (digits[1] == 'x' || digits[1] == 'X'))
            {
                digits = digits.Slice(2);
            }
            else
            {
                return false;
            }

            uint rgb = 0u;

            for (int i = 0; i < 6; i++)
            {
                if (!TryParseHexNibble(digits[i], out uint nibble))
                {
                    return false;
                }

                rgb = (rgb << 4) | nibble;
            }

            uint r = (rgb >> 16) & 0xFFu;
            uint g = (rgb >> 8) & 0xFFu;
            uint b = rgb & 0xFFu;
            abgrColor = 0xFF000000u | (b << 16) | (g << 8) | r;

            return true;
        }

        #endregion

        #region Private Methods

        private static void AppendHexByte(Span<char> destination, ref int position, byte value)
        {
            AppendChar(destination, ref position, ToHexChar((value >> 4) & 0x0F));
            AppendChar(destination, ref position, ToHexChar(value & 0x0F));
        }

        private static char ToHexChar(int nibble)
        {
            return nibble < 10 ? (char)('0' + nibble) : (char)('A' + (nibble - 10));
        }

        private static char ToLowerAscii(char ch)
        {
            return ch is >= 'A' and <= 'Z' ? (char)(ch + ('a' - 'A')) : ch;
        }

        private static ReadOnlySpan<char> TrimStart(ReadOnlySpan<char> text)
        {
            int start = 0;

            while (start < text.Length && char.IsWhiteSpace(text[start]))
            {
                start++;
            }

            return text.Slice(start);
        }

        private static bool TryParseHexNibble(char ch, out uint nibble)
        {
            if (ch is >= '0' and <= '9')
            {
                nibble = (uint)(ch - '0');

                return true;
            }

            if (ch is >= 'a' and <= 'f')
            {
                nibble = (uint)(ch - 'a' + 10);

                return true;
            }

            if (ch is >= 'A' and <= 'F')
            {
                nibble = (uint)(ch - 'A' + 10);

                return true;
            }

            nibble = 0u;

            return false;
        }

        #endregion
    }
}
