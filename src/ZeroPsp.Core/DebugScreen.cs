using System;

using ZeroPsp.Sys.Memory;

namespace ZeroPsp.Core
{
    /// <summary>
    /// Renders ASCII text directly into a 32-bit <c>RGBA8888</c> framebuffer using an embedded 8x8 bitmap font.
    /// </summary>
    /// <remarks>
    /// Supports PSP VRAM allocations and managed <see cref="uint"/> array framebuffers without exposing unsafe code in public signatures.
    /// </remarks>
    public sealed class DebugScreen
    {
        #region Fields

        private uint _backgroundColor = 0xFF000000u;
        private readonly uint[] _cellBgColors;
        private readonly char[] _cellChars;
        private readonly uint[] _cellFgColors;
        private readonly bool[] _cellPresent;
        private readonly int _columns;
        private int _cursorX;
        private int _cursorY;
        private bool _hasDrawnCells;
        private readonly int _height;
        private uint[]? _managedBuffer;
        private unsafe uint* _nativeBuffer;
        private bool _pixelWritesEnabled = true;
        private readonly int _rows;
        private readonly int _stride;
        private uint _textColor = 0xFFFFFFFFu;
        private readonly int _width;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the active background fill color (<c>0xAABBGGRR</c>).
        /// </summary>
        public uint BackgroundColor => _backgroundColor;

        /// <summary>
        /// Gets the number of 8-pixel character columns fitting within <see cref="Width"/>.
        /// </summary>
        public int Columns => _columns;

        /// <summary>
        /// Gets the current 0-based text cursor column.
        /// </summary>
        public int CursorX => _cursorX;

        /// <summary>
        /// Gets the current 0-based text cursor row.
        /// </summary>
        public int CursorY => _cursorY;

        /// <summary>
        /// Gets the framebuffer height in pixels.
        /// </summary>
        public int Height => _height;

        /// <summary>
        /// Gets the number of 8-pixel text rows fitting within <see cref="Height"/>.
        /// </summary>
        public int Rows => _rows;

        /// <summary>
        /// Gets the framebuffer row stride in pixels.
        /// </summary>
        public int Stride => _stride;

        /// <summary>
        /// Gets the active foreground text color (<c>0xAABBGGRR</c>).
        /// </summary>
        public uint TextColor => _textColor;

        /// <summary>
        /// Gets the framebuffer width in pixels.
        /// </summary>
        public int Width => _width;

        internal bool HasDrawnCells => _hasDrawnCells;

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a <see cref="DebugScreen"/> targeting a managed 32-bit framebuffer array.
        /// </summary>
        /// <param name="framebuffer">Managed pixel buffer (<c>Length &gt;= stride * height</c>).</param>
        /// <param name="width">Visible pixel width (default <c>480</c>).</param>
        /// <param name="height">Visible pixel height (default <c>272</c>).</param>
        /// <param name="stride">Row stride in pixels (default <c>512</c>).</param>
        /// <remarks>
        /// Useful for deterministic host-side unit testing without native pointers.
        /// </remarks>
        public DebugScreen(uint[] framebuffer, int width = 480, int height = 272, int stride = 512)
        {
            ArgumentNullException.ThrowIfNull(framebuffer);
            ValidateGeometry(width, height, stride);

            int requiredPixels = checked(stride * height);

            if (framebuffer.Length < requiredPixels)
            {
                throw new ArgumentException($"Framebuffer length ({framebuffer.Length} pixels) is smaller than required {requiredPixels} pixels.", nameof(framebuffer));
            }

            _managedBuffer = framebuffer;

            unsafe
            {
                _nativeBuffer = null;
            }

            _width = width;
            _height = height;
            _stride = stride;
            _columns = width / 8;
            _rows = height / 8;
            int cellCount = _columns * _rows;
            _cellChars = new char[cellCount];
            _cellFgColors = new uint[cellCount];
            _cellBgColors = new uint[cellCount];
            _cellPresent = new bool[cellCount];
        }

        /// <summary>
        /// Initializes a <see cref="DebugScreen"/> targeting a VRAM framebuffer allocation.
        /// </summary>
        /// <param name="vramBuffer">VRAM allocation large enough for <c>stride * height * 4</c> bytes.</param>
        /// <param name="width">Visible pixel width (default <c>480</c>).</param>
        /// <param name="height">Visible pixel height (default <c>272</c>).</param>
        /// <param name="stride">Row stride in pixels (default <c>512</c>).</param>
        /// <remarks>
        /// Validates non-null VRAM backing and sufficient allocation size before constructing the screen.
        /// </remarks>
        public DebugScreen(VramAllocation vramBuffer, int width = 480, int height = 272, int stride = 512)
        {
            unsafe
            {
                if (vramBuffer.Pointer is null)
                {
                    throw new ArgumentNullException(nameof(vramBuffer), "VRAM framebuffer pointer cannot be null.");
                }
            }

            ValidateGeometry(width, height, stride);

            uint requiredBytes = checked((uint)stride * (uint)height * 4u);

            if (vramBuffer.Size < requiredBytes)
            {
                throw new ArgumentException($"VRAM allocation size ({vramBuffer.Size} bytes) is smaller than required {requiredBytes} bytes.", nameof(vramBuffer));
            }

            _managedBuffer = null;

            unsafe
            {
                _nativeBuffer = (uint*)vramBuffer.Pointer;
            }
            _width = width;
            _height = height;
            _stride = stride;
            _columns = width / 8;
            _rows = height / 8;
            int cellCount = _columns * _rows;
            _cellChars = new char[cellCount];
            _cellFgColors = new uint[cellCount];
            _cellBgColors = new uint[cellCount];
            _cellPresent = new bool[cellCount];
        }

        /// <summary>
        /// Initializes a <see cref="DebugScreen"/> targeting a native VRAM or RAM framebuffer pointer.
        /// </summary>
        /// <param name="framebuffer">Non-null pointer to 32-bit <c>RGBA8888</c> pixels.</param>
        /// <param name="width">Visible pixel width (default <c>480</c>).</param>
        /// <param name="height">Visible pixel height (default <c>272</c>).</param>
        /// <param name="stride">Row stride in pixels (default <c>512</c>).</param>
        /// <remarks>
        /// Intended for internal SDK hardware framebuffer binding.
        /// </remarks>
        internal unsafe DebugScreen(uint* framebuffer, int width = 480, int height = 272, int stride = 512)
        {
            if (framebuffer is null)
            {
                throw new ArgumentNullException(nameof(framebuffer), "Framebuffer pointer cannot be null.");
            }

            ValidateGeometry(width, height, stride);

            _managedBuffer = null;
            _nativeBuffer = framebuffer;
            _width = width;
            _height = height;
            _stride = stride;
            _columns = width / 8;
            _rows = height / 8;
            int cellCount = _columns * _rows;
            _cellChars = new char[cellCount];
            _cellFgColors = new uint[cellCount];
            _cellBgColors = new uint[cellCount];
            _cellPresent = new bool[cellCount];
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Fills the visible framebuffer area with <see cref="BackgroundColor"/> and resets the cursor to <c>(0, 0)</c>.
        /// </summary>
        /// <remarks>
        /// Writes directly to the active framebuffer without issuing GE commands.
        /// </remarks>
        public void Clear()
        {
            if (_pixelWritesEnabled)
            {
                Span<uint> span = GetPixelSpan();

                for (int y = 0; y < _height; y++)
                {
                    int rowStart = y * _stride;
                    span.Slice(rowStart, _width).Fill(_backgroundColor);
                }
            }

            _cellPresent.AsSpan().Clear();
            _hasDrawnCells = false;
            _cursorX = 0;
            _cursorY = 0;
        }

        /// <summary>
        /// Sets the background color used when rendering characters and clearing the screen.
        /// </summary>
        /// <param name="abgrColor">32-bit <c>0xAABBGGRR</c> color.</param>
        /// <remarks>
        /// Applies to subsequent <see cref="Write(char)"/>, <see cref="Write(ReadOnlySpan{char})"/>, and <see cref="Clear"/> calls.
        /// </remarks>
        public void SetBackgroundColor(uint abgrColor)
        {
            _backgroundColor = abgrColor;
        }

        /// <summary>
        /// Moves the text cursor to the specified character cell.
        /// </summary>
        /// <param name="column">0-based character column (<c>0..Columns-1</c>).</param>
        /// <param name="row">0-based character row (<c>0..Rows-1</c>).</param>
        /// <remarks>
        /// Throws <see cref="ArgumentOutOfRangeException"/> if coordinates exceed screen bounds.
        /// </remarks>
        public void SetCursor(int column, int row)
        {
            if (column < 0 || column >= _columns)
            {
                throw new ArgumentOutOfRangeException(nameof(column), column, $"Cursor column must be between 0 and {_columns - 1}.");
            }

            if (row < 0 || row >= _rows)
            {
                throw new ArgumentOutOfRangeException(nameof(row), row, $"Cursor row must be between 0 and {_rows - 1}.");
            }

            _cursorX = column;
            _cursorY = row;
        }

        /// <summary>
        /// Sets the foreground text color used for glyph pixels.
        /// </summary>
        /// <param name="abgrColor">32-bit <c>0xAABBGGRR</c> color.</param>
        /// <remarks>
        /// Applies to subsequent character writes.
        /// </remarks>
        public void SetTextColor(uint abgrColor)
        {
            _textColor = abgrColor;
        }

        /// <summary>
        /// Renders a single character at the current cursor position and advances the cursor.
        /// </summary>
        /// <param name="ch">The character to write (<c>\n</c>, <c>\r</c>, <c>\t</c>, or printable ASCII).</param>
        /// <remarks>
        /// Automatically wraps lines and scrolls the framebuffer upward when writing past the final row.
        /// </remarks>
        public void Write(char ch)
        {
            Span<uint> pixels = GetPixelSpan();
            WriteCharCore(pixels, ch);
        }

        /// <summary>
        /// Renders a string of characters starting at the current cursor position.
        /// </summary>
        /// <param name="text">The characters to render.</param>
        /// <remarks>
        /// Handles <c>\n</c>, <c>\r</c>, <c>\t</c>, line wrapping, and scrolling.
        /// </remarks>
        public void Write(ReadOnlySpan<char> text)
        {
            Span<uint> pixels = GetPixelSpan();

            for (int i = 0; i < text.Length; i++)
            {
                WriteCharCore(pixels, text[i]);
            }
        }

        /// <summary>
        /// Renders a string followed by a newline (<c>\n</c>).
        /// </summary>
        /// <param name="text">The text to render before advancing to the next line.</param>
        /// <remarks>
        /// Calling with empty span advances the cursor to column <c>0</c> of the next row.
        /// </remarks>
        public void WriteLine(ReadOnlySpan<char> text = default)
        {
            Span<uint> pixels = GetPixelSpan();

            for (int i = 0; i < text.Length; i++)
            {
                WriteCharCore(pixels, text[i]);
            }

            WriteCharCore(pixels, '\n');
        }

        #endregion

        #region Internal Methods

        internal void SetManagedBuffer(uint[] framebuffer)
        {
            ArgumentNullException.ThrowIfNull(framebuffer);

            int requiredPixels = checked(_stride * _height);

            if (framebuffer.Length < requiredPixels)
            {
                throw new ArgumentException($"Framebuffer length ({framebuffer.Length} pixels) is smaller than required {requiredPixels} pixels.", nameof(framebuffer));
            }

            _managedBuffer = framebuffer;

            unsafe
            {
                _nativeBuffer = null;
            }
        }

        internal unsafe void SetNativeBuffer(uint* framebuffer)
        {
            if (framebuffer is null)
            {
                throw new ArgumentNullException(nameof(framebuffer), "Framebuffer pointer cannot be null.");
            }

            _managedBuffer = null;
            _nativeBuffer = framebuffer;
        }

        internal void SetPixelWritesEnabled(bool enabled)
        {
            _pixelWritesEnabled = enabled;
        }

        internal bool TryGetCell(int column, int row, out char ch, out uint fgColor, out uint bgColor)
        {
            int index = (row * _columns) + column;

            if (!_cellPresent[index])
            {
                ch = '\0';
                fgColor = 0u;
                bgColor = 0u;

                return false;
            }

            ch = _cellChars[index];
            fgColor = _cellFgColors[index];
            bgColor = _cellBgColors[index];

            return true;
        }

        #endregion

        #region Private Methods

        private void AdvanceLine(Span<uint> pixels)
        {
            _cursorX = 0;

            if (_cursorY + 1 < _rows)
            {
                _cursorY++;

                return;
            }

            ScrollUpOneRow(pixels);
        }

        private unsafe Span<uint> GetPixelSpan()
        {
            if (!_pixelWritesEnabled)
            {
                return Span<uint>.Empty;
            }

            if (_managedBuffer is not null)
            {
                return _managedBuffer.AsSpan();
            }

            return new Span<uint>(ToUncachedEdramPointer(_nativeBuffer), _stride * _height);
        }

        private void RenderGlyph(Span<uint> pixels, int cellX, int cellY, char ch)
        {
            int cellIndex = (cellY * _columns) + cellX;
            _cellChars[cellIndex] = ch;
            _cellFgColors[cellIndex] = _textColor;
            _cellBgColors[cellIndex] = _backgroundColor;
            _cellPresent[cellIndex] = true;
            _hasDrawnCells = true;

            if (!_pixelWritesEnabled)
            {
                return;
            }

            ReadOnlySpan<byte> glyph = BitmapFont8x8.GetGlyph(ch);
            int baseX = cellX * 8;
            int baseY = cellY * 8;

            for (int py = 0; py < 8; py++)
            {
                byte rowBits = glyph[py];
                int rowOffset = ((baseY + py) * _stride) + baseX;

                for (int px = 0; px < 8; px++)
                {
                    bool set = (rowBits & (0x80 >> px)) != 0;
                    pixels[rowOffset + px] = set ? _textColor : _backgroundColor;
                }
            }
        }

        private void ScrollUpOneRow(Span<uint> pixels)
        {
            if (_rows > 1)
            {
                int shiftCount = (_rows - 1) * _columns;

                for (int i = 0; i < shiftCount; i++)
                {
                    int src = i + _columns;
                    _cellChars[i] = _cellChars[src];
                    _cellFgColors[i] = _cellFgColors[src];
                    _cellBgColors[i] = _cellBgColors[src];
                    _cellPresent[i] = _cellPresent[src];
                }

                for (int i = shiftCount; i < _rows * _columns; i++)
                {
                    _cellPresent[i] = false;
                }
            }
            else
            {
                _cellPresent.AsSpan().Clear();
            }

            if (_pixelWritesEnabled)
            {
                int copyPixelRows = (_rows - 1) * 8;

                for (int y = 0; y < copyPixelRows; y++)
                {
                    int srcRow = (y + 8) * _stride;
                    int dstRow = y * _stride;
                    pixels.Slice(srcRow, _width).CopyTo(pixels.Slice(dstRow, _width));
                }

                for (int y = copyPixelRows; y < _rows * 8; y++)
                {
                    pixels.Slice(y * _stride, _width).Fill(_backgroundColor);
                }
            }

            _cursorY = _rows - 1;
        }

        private static unsafe uint* ToUncachedEdramPointer(uint* ptr)
        {
            nuint addr = (nuint)ptr;

            if (addr >= 0x04000000u && addr < 0x04200000u)
            {
                return (uint*)(addr | 0x40000000u);
            }

            return ptr;
        }

        private static void ValidateGeometry(int width, int height, int stride)
        {
            if (width < 8)
            {
                throw new ArgumentOutOfRangeException(nameof(width), width, "DebugScreen width must be at least 8 pixels.");
            }

            if (height < 8)
            {
                throw new ArgumentOutOfRangeException(nameof(height), height, "DebugScreen height must be at least 8 pixels.");
            }

            if (stride < width)
            {
                throw new ArgumentOutOfRangeException(nameof(stride), stride, $"DebugScreen stride ({stride}) cannot be smaller than width ({width}).");
            }

            _ = checked(stride * height);
        }

        private void WriteCharCore(Span<uint> pixels, char ch)
        {
            if (ch == '\r')
            {
                _cursorX = 0;

                return;
            }

            if (ch == '\n')
            {
                AdvanceLine(pixels);

                return;
            }

            if (ch == '\t')
            {
                int spaces = 4 - (_cursorX & 3);

                for (int s = 0; s < spaces; s++)
                {
                    WriteCharCore(pixels, ' ');
                }

                return;
            }

            RenderGlyph(pixels, _cursorX, _cursorY, ch);
            _cursorX++;

            if (_cursorX >= _columns)
            {
                AdvanceLine(pixels);
            }
        }

        #endregion
    }
}
