using System;
using System.Buffers.Binary;
using System.IO;

using FluentAssertions;

using Xunit;

namespace ZeroPsp.Tools.Tests
{
    public sealed class PbpTests
    {
        #region Public Methods

        [Fact]
        public void Pack_AllEightSectionsPopulated_ProducesExactOffsetsAndRoundTrips()
        {
            byte[] sfo = [0x00, 0x50, 0x53, 0x46];
            byte[] icon0 = [0x89, 0x50, 0x4E, 0x47, 0x0D];
            byte[] icon1 = [0x50, 0x4D, 0x46];
            byte[] pic0 = [0x01, 0x02];
            byte[] pic1 = [0x03, 0x04, 0x05, 0x06];
            byte[] snd0 = [0x52, 0x49, 0x46, 0x46];
            byte[] dataPsp = [0x7F, 0x45, 0x4C, 0x46, 0xAA, 0xBB];
            byte[] dataPsar = [0x50, 0x53, 0x41, 0x52, 0x99];

            PbpArchive archive = new(sfo, dataPsp, icon0, icon1, pic0, pic1, snd0, dataPsar);
            byte[] packed = PbpPacker.Pack(archive);

            uint[] expectedOffsets = [40u, 44u, 49u, 52u, 54u, 58u, 62u, 68u];

            for (int i = 0; i < 8; i++)
            {
                uint actualOffset = BinaryPrimitives.ReadUInt32LittleEndian(packed.AsSpan(8 + (i * 4), 4));
                actualOffset.Should().Be(expectedOffsets[i]);
            }

            packed.Length.Should().Be(73);

            PbpArchive unpacked = PbpUnpacker.Unpack(packed);
            unpacked.ParamSfo.Should().Equal(sfo);
            unpacked.Icon0Png.Should().Equal(icon0);
            unpacked.Icon1Pmf.Should().Equal(icon1);
            unpacked.Pic0Png.Should().Equal(pic0);
            unpacked.Pic1Png.Should().Equal(pic1);
            unpacked.Snd0At3.Should().Equal(snd0);
            unpacked.DataPsp.Should().Equal(dataPsp);
            unpacked.DataPsar.Should().Equal(dataPsar);
        }

        [Fact]
        public void Pack_MinimalArchiveWithEmptyOptionalSlots_ProducesExact40ByteHeaderAndRoundTrips()
        {
            byte[] paramSfo = [0x11, 0x22, 0x33];
            byte[] dataPsp = [0x44, 0x55, 0x66, 0x77];

            byte[] actual = PbpPacker.Pack(new PbpArchive(paramSfo, dataPsp));
            byte[] expected =
            [
                // "\0PBP" + version 0x00010000
                0x00, 0x50, 0x42, 0x50,
                0x00, 0x00, 0x01, 0x00,
                // Offsets: PARAM.SFO=40, ICON0..SND0 & DATA.PSP=43, DATA.PSAR=47
                0x28, 0x00, 0x00, 0x00,
                0x2B, 0x00, 0x00, 0x00,
                0x2B, 0x00, 0x00, 0x00,
                0x2B, 0x00, 0x00, 0x00,
                0x2B, 0x00, 0x00, 0x00,
                0x2B, 0x00, 0x00, 0x00,
                0x2B, 0x00, 0x00, 0x00,
                0x2F, 0x00, 0x00, 0x00,
                // Payloads
                0x11, 0x22, 0x33,
                0x44, 0x55, 0x66, 0x77
            ];

            actual.Should().Equal(expected);

            PbpArchive unpacked = PbpUnpacker.Unpack(actual);
            unpacked.ParamSfo.Should().Equal(paramSfo);
            unpacked.Icon0Png.Should().BeEmpty();
            unpacked.Icon1Pmf.Should().BeEmpty();
            unpacked.Pic0Png.Should().BeEmpty();
            unpacked.Pic1Png.Should().BeEmpty();
            unpacked.Snd0At3.Should().BeEmpty();
            unpacked.DataPsp.Should().Equal(dataPsp);
            unpacked.DataPsar.Should().BeEmpty();
        }

        [Fact]
        public void Unpack_RejectsTruncatedInvalidMagicAndNonMonotonicOffsets()
        {
            byte[] valid = PbpPacker.Pack(new PbpArchive([0x01], [0x02]));

            Action actSmall = () => _ = PbpUnpacker.Unpack(new byte[39]);
            actSmall.Should().Throw<InvalidDataException>()
                .WithMessage("PBP buffer is too small (39 bytes; minimum 40 bytes).");

            byte[] badMagic = (byte[])valid.Clone();
            badMagic[1] = (byte)'X';
            Action actBadMagic = () => _ = PbpUnpacker.Unpack(badMagic);
            actBadMagic.Should().Throw<InvalidDataException>()
                .WithMessage("Invalid PBP magic: 0x50425800 (expected 0x50425000).");

            byte[] badVersion = (byte[])valid.Clone();
            BinaryPrimitives.WriteUInt32LittleEndian(badVersion.AsSpan(4, 4), 0x00020000u);
            Action actBadVersion = () => _ = PbpUnpacker.Unpack(badVersion);
            actBadVersion.Should().Throw<InvalidDataException>()
                .WithMessage("Unsupported PBP version: 0x00020000 (expected 0x00010000).");

            byte[] badOffset = (byte[])valid.Clone();
            BinaryPrimitives.WriteUInt32LittleEndian(badOffset.AsSpan(8, 4), 32u);
            Action actBadOffset = () => _ = PbpUnpacker.Unpack(badOffset);
            actBadOffset.Should().Throw<InvalidDataException>()
                .WithMessage("PBP section 0 offset (32) is out of order or exceeds file size (42).");
        }

        #endregion
    }
}
