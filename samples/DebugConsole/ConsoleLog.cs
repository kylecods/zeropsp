using System;

namespace DebugConsole
{
    /// <summary>
    /// Semantic severity/color category for a line stored in <see cref="ConsoleLog"/>.
    /// </summary>
    /// <remarks>
    /// Maps directly to console text colors during <c>DebugScreen</c> rendering.
    /// </remarks>
    public enum ConsoleLogKind
    {
        /// <summary>
        /// Standard informational output.
        /// </summary>
        Info = 0,

        /// <summary>
        /// Echoed user command line.
        /// </summary>
        Command = 1,

        /// <summary>
        /// Confirmation message for a completed command.
        /// </summary>
        Success = 2,

        /// <summary>
        /// Validation or unknown-command error message.
        /// </summary>
        Error = 3
    }

    /// <summary>
    /// Fixed-capacity, zero-allocation ring buffer of console output lines.
    /// </summary>
    /// <remarks>
    /// Pre-allocates flat backing arrays at construction time so appending lines never allocates on the PSP bump heap.
    /// </remarks>
    public sealed class ConsoleLog
    {
        #region Fields

        /// <summary>
        /// Maximum character length stored per log line (fits comfortably within the 60-column PSP debug screen).
        /// </summary>
        public const int MaxLineLength = 58;

        private readonly int _capacity;
        private readonly char[] _chars;
        private int _count;
        private readonly ConsoleLogKind[] _kinds;
        private readonly int[] _lengths;
        private int _scrollOffset;
        private int _writeIndex;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the maximum number of lines retained before oldest entries are overwritten.
        /// </summary>
        public int Capacity => _capacity;

        /// <summary>
        /// Gets the number of lines currently stored in the ring buffer.
        /// </summary>
        public int Count => _count;

        /// <summary>
        /// Gets the number of lines scrolled upward from the bottom of the log.
        /// </summary>
        public int ScrollOffset => _scrollOffset;

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a <see cref="ConsoleLog"/> ring buffer with the specified line capacity.
        /// </summary>
        /// <param name="capacity">Maximum retained lines (must be at least <c>1</c>).</param>
        /// <remarks>
        /// Allocates all storage upfront so subsequent appends are O(line length) and allocation-free.
        /// </remarks>
        public ConsoleLog(int capacity = 64)
        {
            if (capacity < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "Console log capacity must be at least 1.");
            }

            _capacity = capacity;
            _chars = new char[capacity * MaxLineLength];
            _lengths = new int[capacity];
            _kinds = new ConsoleLogKind[capacity];
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Appends a line of text to the ring buffer, wrapping cleanly when longer than <see cref="MaxLineLength"/>.
        /// </summary>
        /// <param name="text">Text to append.</param>
        /// <param name="kind">Semantic category controlling rendered text color.</param>
        /// <remarks>
        /// Resets <see cref="ScrollOffset"/> to <c>0</c> so the latest output is immediately visible.
        /// </remarks>
        public void AppendLine(ReadOnlySpan<char> text, ConsoleLogKind kind = ConsoleLogKind.Info)
        {
            if (text.IsEmpty)
            {
                AppendSingleSegment(ReadOnlySpan<char>.Empty, kind);

                return;
            }

            int offset = 0;

            while (offset < text.Length)
            {
                int chunkLen = Math.Min(MaxLineLength, text.Length - offset);
                AppendSingleSegment(text.Slice(offset, chunkLen), kind);
                offset += chunkLen;
            }
        }

        /// <summary>
        /// Removes all lines from the log and resets the scroll offset.
        /// </summary>
        /// <remarks>
        /// Does not reallocate backing storage.
        /// </remarks>
        public void Clear()
        {
            _count = 0;
            _writeIndex = 0;
            _scrollOffset = 0;
        }

        /// <summary>
        /// Returns the line at <paramref name="indexFromOldest"/> along with its <see cref="ConsoleLogKind"/>.
        /// </summary>
        /// <param name="indexFromOldest">Zero-based index from the oldest retained entry (<c>0..Count-1</c>).</param>
        /// <param name="kind">Receives the stored line category.</param>
        /// <returns>
        /// A read-only slice over the stored line characters.
        /// </returns>
        /// <remarks>
        /// Throws <see cref="ArgumentOutOfRangeException"/> if <paramref name="indexFromOldest"/> is out of bounds.
        /// </remarks>
        public ReadOnlySpan<char> GetLine(int indexFromOldest, out ConsoleLogKind kind)
        {
            if (indexFromOldest < 0 || indexFromOldest >= _count)
            {
                throw new ArgumentOutOfRangeException(nameof(indexFromOldest), indexFromOldest, "Log line index is out of range.");
            }

            int oldestIndex = _count < _capacity ? 0 : _writeIndex;
            int slot = (oldestIndex + indexFromOldest) % _capacity;
            kind = _kinds[slot];

            return new ReadOnlySpan<char>(_chars, slot * MaxLineLength, _lengths[slot]);
        }

        /// <summary>
        /// Adjusts <see cref="ScrollOffset"/> by <paramref name="deltaLines"/> clamped to the scrollable range for <paramref name="visibleRows"/>.
        /// </summary>
        /// <param name="deltaLines">Positive to scroll upward toward older lines; negative to scroll downward toward newer lines.</param>
        /// <param name="visibleRows">Number of rows displayed by the console viewport.</param>
        /// <remarks>
        /// Clamps safely to <c>0</c> when total lines do not exceed <paramref name="visibleRows"/>.
        /// </remarks>
        public void Scroll(int deltaLines, int visibleRows)
        {
            int maxOffset = Math.Max(0, _count - visibleRows);
            int next = _scrollOffset + deltaLines;

            if (next < 0)
            {
                next = 0;
            }
            else if (next > maxOffset)
            {
                next = maxOffset;
            }

            _scrollOffset = next;
        }

        #endregion

        #region Private Methods

        private void AppendSingleSegment(ReadOnlySpan<char> segment, ConsoleLogKind kind)
        {
            int slot = _writeIndex;
            int destOffset = slot * MaxLineLength;
            int len = Math.Min(segment.Length, MaxLineLength);

            if (len > 0)
            {
                segment.Slice(0, len).CopyTo(_chars.AsSpan(destOffset, len));
            }

            _lengths[slot] = len;
            _kinds[slot] = kind;
            _writeIndex = (_writeIndex + 1) % _capacity;

            if (_count < _capacity)
            {
                _count++;
            }

            _scrollOffset = 0;
        }

        #endregion
    }
}
