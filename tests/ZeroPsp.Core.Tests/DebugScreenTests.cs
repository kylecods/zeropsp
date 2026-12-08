using System;

using FluentAssertions;

using Xunit;

namespace ZeroPsp.Core.Tests
{
    public sealed class DebugScreenTests
    {
        #region Public Methods

        [Fact]
        public void Clear_FillsVisibleAreaAndResetsCursor()
        {
            const int width = 32;
            const int height = 16;
            const int stride = 64;
            uint[] pixels = new uint[stride * height];

            DebugScreen screen = new(pixels, width, height, stride);
            screen.SetTextColor(0xFF00FF00u);
            screen.SetBackgroundColor(0xFF102030u);
            screen.Write("AB");
            screen.CursorX.Should().Be(2);

            screen.Clear();
            screen.CursorX.Should().Be(0);
            screen.CursorY.Should().Be(0);
            screen.HasDrawnCells.Should().BeFalse();

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    pixels[(y * stride) + x].Should().Be(0xFF102030u);
                }
            }
        }

        [Fact]
        public void CellTracking_RecordsScrollsAndClearsIndependentlyOfPixelWrites()
        {
            uint[] pixels = new uint[16 * 16];
            DebugScreen screen = new(pixels, width: 16, height: 16, stride: 16);
            screen.SetPixelWritesEnabled(false);
            screen.SetTextColor(0xFF112233u);
            screen.SetBackgroundColor(0x80445566u);

            screen.HasDrawnCells.Should().BeFalse();
            screen.Write("A\nC");
            screen.HasDrawnCells.Should().BeTrue();
            pixels[0].Should().Be(0u);

            screen.TryGetCell(0, 0, out char c00, out uint fg00, out uint bg00).Should().BeTrue();
            c00.Should().Be('A');
            fg00.Should().Be(0xFF112233u);
            bg00.Should().Be(0x80445566u);

            screen.TryGetCell(0, 1, out char c01, out _, out _).Should().BeTrue();
            c01.Should().Be('C');

            screen.Write("DE");
            screen.TryGetCell(0, 0, out char scrolled00, out _, out _).Should().BeTrue();
            scrolled00.Should().Be('C');
            screen.TryGetCell(1, 0, out char scrolled10, out _, out _).Should().BeTrue();
            scrolled10.Should().Be('D');
            screen.TryGetCell(0, 1, out char scrolled01, out _, out _).Should().BeTrue();
            scrolled01.Should().Be('E');

            screen.Clear();
            screen.HasDrawnCells.Should().BeFalse();
            screen.TryGetCell(0, 0, out _, out _, out _).Should().BeFalse();
        }

        [Fact]
        public void DebugScreen_InvalidArguments_ThrowExactExceptions()
        {
            Action nullManaged = static () => _ = new DebugScreen((uint[])null!);
            nullManaged.Should().Throw<ArgumentNullException>()
                .WithMessage("Value cannot be null. (Parameter 'framebuffer')");

            unsafe
            {
                Action nullPtr = static () => _ = new DebugScreen((uint*)null);
                nullPtr.Should().Throw<ArgumentNullException>()
                    .WithMessage("Framebuffer pointer cannot be null. (Parameter 'framebuffer')");

                Action overflowStride = static () => _ = new DebugScreen((uint*)0x04000000, 480, int.MaxValue, 512);
                overflowStride.Should().Throw<OverflowException>()
                    .WithMessage("Arithmetic operation resulted in an overflow.");
            }

            Action smallWidth = static () => _ = new DebugScreen(new uint[64], 4, 8, 8);
            smallWidth.Should().Throw<ArgumentOutOfRangeException>()
                .WithMessage($"DebugScreen width must be at least 8 pixels. (Parameter 'width'){Environment.NewLine}Actual value was 4.");

            Action smallBuffer = static () => _ = new DebugScreen(new uint[10], 8, 8, 8);
            smallBuffer.Should().Throw<ArgumentException>()
                .WithMessage("Framebuffer length (10 pixels) is smaller than required 64 pixels. (Parameter 'framebuffer')");

            DebugScreen screen = new(new uint[64], 8, 8, 8);
            Action badCol = () => screen.SetCursor(1, 0);
            badCol.Should().Throw<ArgumentOutOfRangeException>()
                .WithMessage($"Cursor column must be between 0 and 0. (Parameter 'column'){Environment.NewLine}Actual value was 1.");
        }

        [Fact]
        public void Write_RendersExact8x8GlyphPixelsWrapsAndScrolls()
        {
            const int width = 16;
            const int height = 16;
            const int stride = 16;
            uint[] pixels = new uint[stride * height];

            DebugScreen screen = new(pixels, width, height, stride);
            screen.SetTextColor(0xFFFFFFFFu);
            screen.SetBackgroundColor(0xFF000000u);
            screen.Clear();

            screen.Write('A');
            screen.CursorX.Should().Be(1);
            screen.CursorY.Should().Be(0);

            byte[] expectedA = [0x38, 0x6C, 0xC6, 0xFE, 0xC6, 0xC6, 0xC6, 0x00];

            for (int py = 0; py < 8; py++)
            {
                for (int px = 0; px < 8; px++)
                {
                    uint expectedColor = (expectedA[py] & (0x80 >> px)) != 0 ? 0xFFFFFFFFu : 0xFF000000u;
                    pixels[(py * stride) + px].Should().Be(expectedColor);
                }
            }

            screen.Write("B\nC");
            screen.CursorX.Should().Be(1);
            screen.CursorY.Should().Be(1);

            byte[] expectedC = [0x3C, 0x66, 0xC0, 0xC0, 0xC0, 0x66, 0x3C, 0x00];

            for (int py = 0; py < 8; py++)
            {
                for (int px = 0; px < 8; px++)
                {
                    uint expectedColor = (expectedC[py] & (0x80 >> px)) != 0 ? 0xFFFFFFFFu : 0xFF000000u;
                    pixels[((8 + py) * stride) + px].Should().Be(expectedColor);
                }
            }

            screen.Write("D");
            screen.CursorX.Should().Be(0);
            screen.CursorY.Should().Be(1);

            for (int py = 0; py < 8; py++)
            {
                for (int px = 0; px < 8; px++)
                {
                    uint expectedColor = (expectedC[py] & (0x80 >> px)) != 0 ? 0xFFFFFFFFu : 0xFF000000u;
                    pixels[(py * stride) + px].Should().Be(expectedColor);
                }
            }
        }

        #endregion
    }
}
