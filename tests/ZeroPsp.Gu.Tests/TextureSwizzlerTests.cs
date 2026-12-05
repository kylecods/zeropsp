using System;

using FluentAssertions;

using Xunit;

namespace ZeroPsp.Gu.Tests
{
    public sealed class TextureSwizzlerTests
    {
        #region Public Methods

        [Fact]
        public void Swizzle_32x16Texture_ReordersIntoExact16x8BlocksAndUnswizzlesBack()
        {
            const int byteWidth = 32;
            const int height = 16;
            byte[] linear = new byte[byteWidth * height];

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < byteWidth; x++)
                {
                    linear[(y * byteWidth) + x] = (byte)(((y & 0x0F) << 4) | ((x >> 1) & 0x0F));
                }
            }

            byte[] swizzled = new byte[byteWidth * height];
            TextureSwizzler.Swizzle(linear, swizzled, byteWidth, height);

            byte[] expectedTile1Row0 = new byte[16];
            Array.Copy(linear, 16, expectedTile1Row0, 0, 16);
            swizzled.AsSpan(128, 16).ToArray().Should().Equal(expectedTile1Row0);

            byte[] expectedTile2Row0 = new byte[16];
            Array.Copy(linear, 8 * byteWidth, expectedTile2Row0, 0, 16);
            swizzled.AsSpan(256, 16).ToArray().Should().Equal(expectedTile2Row0);

            byte[] roundTripped = new byte[byteWidth * height];
            TextureSwizzler.Unswizzle(swizzled, roundTripped, byteWidth, height);
            roundTripped.Should().Equal(linear);
        }

        [Fact]
        public void Swizzle_InvalidDimensionsOrBuffers_ThrowExactExceptions()
        {
            byte[] buf = new byte[256];

            Action badWidth = () => TextureSwizzler.Swizzle(buf, buf, 12, 8);
            badWidth.Should().Throw<ArgumentOutOfRangeException>()
                .WithMessage($"Texture byte width must be a positive multiple of 16 bytes. (Parameter 'byteWidth'){Environment.NewLine}Actual value was 12.");

            Action badHeight = () => TextureSwizzler.Swizzle(buf, buf, 16, 4);
            badHeight.Should().Throw<ArgumentOutOfRangeException>()
                .WithMessage($"Texture height must be a positive multiple of 8 rows. (Parameter 'height'){Environment.NewLine}Actual value was 4.");

            Action smallSrc = () => TextureSwizzler.Swizzle(new byte[64], buf, 16, 8);
            smallSrc.Should().Throw<ArgumentException>()
                .WithMessage("Source buffer length (64 bytes) is smaller than required 128 bytes. (Parameter 'source')");

            Action smallDst = () => TextureSwizzler.Swizzle(buf, new byte[64], 16, 8);
            smallDst.Should().Throw<ArgumentException>()
                .WithMessage("Destination buffer length (64 bytes) is smaller than required 128 bytes. (Parameter 'destination')");

            Action overlapping = () => TextureSwizzler.Swizzle(buf.AsSpan(0, 128), buf.AsSpan(64, 128), 16, 8);
            overlapping.Should().Throw<ArgumentException>()
                .WithMessage("Source and destination spans cannot overlap. (Parameter 'destination')");
        }

        #endregion
    }
}
