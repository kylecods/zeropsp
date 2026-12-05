using System;
using System.Buffers.Binary;
using System.IO;
using System.Linq;

using FluentAssertions;

using Xunit;

namespace ZeroPsp.Tools.Tests
{
    public sealed class SfoTests
    {
        #region Public Methods

        [Fact]
        public void CreateHomebrew_WritesStandardKeysAndRoundTrips()
        {
            SfoDocument document = SfoDocument.CreateHomebrew(
                title: "ZeroC# PSP",
                discId: "ZPSP00001",
                discVersion: "1.20",
                category: "MG",
                bootable: 1u,
                parentalLevel: 1u,
                pspSystemVersion: "1.50",
                region: 0x8000u);

            byte[] bytes = SfoWriter.Write(document);
            SfoDocument roundTripped = SfoReader.Read(bytes);

            roundTripped.Version.Should().Be(0x00000101u);
            roundTripped.Entries.Select(static e => e.Key).Should().Equal(
                "BOOTABLE",
                "CATEGORY",
                "DISC_ID",
                "DISC_VERSION",
                "PARENTAL_LEVEL",
                "PSP_SYSTEM_VER",
                "REGION",
                "TITLE");

            roundTripped.GetUInt32("BOOTABLE").Should().Be(1u);
            roundTripped.GetString("CATEGORY").Should().Be("MG");
            roundTripped.GetString("DISC_ID").Should().Be("ZPSP00001");
            roundTripped.GetString("DISC_VERSION").Should().Be("1.20");
            roundTripped.GetUInt32("PARENTAL_LEVEL").Should().Be(1u);
            roundTripped.GetString("PSP_SYSTEM_VER").Should().Be("1.50");
            roundTripped.GetUInt32("REGION").Should().Be(0x8000u);
            roundTripped.GetString("TITLE").Should().Be("ZeroC# PSP");

            uint keyTableStart = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(8, 4));
            uint dataTableStart = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(12, 4));
            uint entryCount = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(16, 4));

            entryCount.Should().Be(8u);
            keyTableStart.Should().Be(148u);
            (dataTableStart % 4u).Should().Be(0u);
            bytes.Length.Should().Be((int)dataTableStart + 176);
        }

        [Fact]
        public void EntryValidation_RejectsInvalidInputs()
        {
            Action whitespaceKey = static () => _ = SfoEntry.CreateInt32("   ", 1u);
            Action embeddedNull = static () => _ = SfoEntry.CreateUtf8("TITLE", "Bad\0Title");
            Action smallMaxLength = static () => _ = SfoEntry.CreateUtf8("TITLE", "Hello", 4u);

            whitespaceKey.Should().Throw<ArgumentException>()
                .WithMessage("The value cannot be an empty string or composed entirely of whitespace. (Parameter 'key')");
            embeddedNull.Should().Throw<ArgumentException>()
                .WithMessage("SFO UTF-8 string values cannot contain embedded null characters. (Parameter 'value')");
            smallMaxLength.Should().Throw<ArgumentOutOfRangeException>()
                .WithMessage($"Allocated SFO slot size (4 bytes) is smaller than required data length (6 bytes). (Parameter 'maxLength'){Environment.NewLine}Actual value was 4.");
        }

        [Fact]
        public void Read_RejectsInvalidMagicVersionAndOutOfBoundsTables()
        {
            byte[] valid = SfoWriter.Write(SfoDocument.CreateHomebrew("Test"));

            byte[] tooShort = new byte[19];
            Action actTooShort = () => _ = SfoReader.Read(tooShort);
            actTooShort.Should().Throw<InvalidDataException>()
                .WithMessage("SFO buffer is too small (19 bytes; minimum 20 bytes).");

            byte[] badMagic = (byte[])valid.Clone();
            badMagic[0] = 0xFF;
            Action actBadMagic = () => _ = SfoReader.Read(badMagic);
            actBadMagic.Should().Throw<InvalidDataException>()
                .WithMessage("Invalid SFO magic: 0x465350FF (expected 0x46535000).");

            byte[] badVersion = (byte[])valid.Clone();
            BinaryPrimitives.WriteUInt32LittleEndian(badVersion.AsSpan(4, 4), 0x00000200u);
            Action actBadVersion = () => _ = SfoReader.Read(badVersion);
            actBadVersion.Should().Throw<InvalidDataException>()
                .WithMessage("Unsupported SFO version: 0x00000200 (expected 0x00000101).");

            byte[] badDataOffset = (byte[])valid.Clone();
            BinaryPrimitives.WriteUInt32LittleEndian(badDataOffset.AsSpan(20 + 12, 4), 0x100000u);
            Action actBadDataOffset = () => _ = SfoReader.Read(badDataOffset);
            actBadDataOffset.Should().Throw<InvalidDataException>()
                .WithMessage("SFO entry 'BOOTABLE' data range [1048808..1048812) exceeds file length (408).");

            byte[] duplicateKey = SfoWriter.Write(new SfoDocument([SfoEntry.CreateInt32("AAA", 1u), SfoEntry.CreateInt32("BBB", 2u)]));
            duplicateKey[20 + 16] = 0;
            Action actDuplicateKey = () => _ = SfoReader.Read(duplicateKey);
            actDuplicateKey.Should().Throw<InvalidDataException>()
                .WithMessage("SFO contains duplicate key 'AAA'.");

            byte[] badIntMaxLen = SfoWriter.Write(new SfoDocument([SfoEntry.CreateInt32("BOOT", 1u)]));
            BinaryPrimitives.WriteUInt32LittleEndian(badIntMaxLen.AsSpan(20 + 8, 4), 8u);
            Action actBadIntMaxLen = () => _ = SfoReader.Read(badIntMaxLen);
            actBadIntMaxLen.Should().Throw<InvalidDataException>()
                .WithMessage("SFO entry 'BOOT' data range [44..52) exceeds file length (48).");

            byte[] badIntMaxLenInBounds = new byte[badIntMaxLen.Length + 4];
            badIntMaxLen.CopyTo(badIntMaxLenInBounds, 0);
            BinaryPrimitives.WriteUInt32LittleEndian(badIntMaxLenInBounds.AsSpan(20 + 8, 4), 8u);
            Action actBadIntMaxLenInBounds = () => _ = SfoReader.Read(badIntMaxLenInBounds);
            actBadIntMaxLenInBounds.Should().Throw<InvalidDataException>()
                .WithMessage("SFO Int32 entry 'BOOT' must have dataMaxLength 4 (found 8).");

            byte[] embeddedNullUtf8 = SfoWriter.Write(new SfoDocument([SfoEntry.CreateUtf8("TITLE", "AB", 4u)]));
            uint titleDataStart = BinaryPrimitives.ReadUInt32LittleEndian(embeddedNullUtf8.AsSpan(12, 4));
            embeddedNullUtf8[titleDataStart] = 0;
            Action actEmbeddedNullUtf8 = () => _ = SfoReader.Read(embeddedNullUtf8);
            actEmbeddedNullUtf8.Should().Throw<InvalidDataException>()
                .WithMessage("SFO UTF-8 entry 'TITLE' contains embedded null characters.");
        }

        [Fact]
        public void Write_SingleEntries_ProducesExactBinaryLayoutAndRoundTrips()
        {
            SfoDocument document = new(
            [
                SfoEntry.CreateUtf8("TITLE", "Hi", 8u),
                SfoEntry.CreateInt32("BOOT", 0x12345678u),
                SfoEntry.CreateUtf8Special("RAW", "AB")
            ]);

            byte[] actual = SfoWriter.Write(document);

            byte[] expected =
            [
                // Header: "\0PSF", version 0x0101, keyTableStart=68, dataTableStart=84, entryCount=3
                0x00, 0x50, 0x53, 0x46,
                0x01, 0x01, 0x00, 0x00,
                0x44, 0x00, 0x00, 0x00,
                0x54, 0x00, 0x00, 0x00,
                0x03, 0x00, 0x00, 0x00,
                // Entry 0 ("BOOT"): keyOff=0, fmt=0x0404, len=4, max=4, dataOff=0
                0x00, 0x00, 0x04, 0x04, 0x04, 0x00, 0x00, 0x00, 0x04, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
                // Entry 1 ("RAW"): keyOff=5, fmt=0x0004, len=2, max=4, dataOff=4
                0x05, 0x00, 0x04, 0x00, 0x02, 0x00, 0x00, 0x00, 0x04, 0x00, 0x00, 0x00, 0x04, 0x00, 0x00, 0x00,
                // Entry 2 ("TITLE"): keyOff=9, fmt=0x0204, len=3, max=8, dataOff=8
                0x09, 0x00, 0x04, 0x02, 0x03, 0x00, 0x00, 0x00, 0x08, 0x00, 0x00, 0x00, 0x08, 0x00, 0x00, 0x00,
                // Key table at 0x44 (68): "BOOT\0RAW\0TITLE\0" (15 bytes) + 1 zero pad byte -> 0x54 (84)
                (byte)'B', (byte)'O', (byte)'O', (byte)'T', 0x00,
                (byte)'R', (byte)'A', (byte)'W', 0x00,
                (byte)'T', (byte)'I', (byte)'T', (byte)'L', (byte)'E', 0x00,
                0x00,
                // Data table at 0x54 (84):
                0x78, 0x56, 0x34, 0x12,
                (byte)'A', (byte)'B', 0x00, 0x00,
                (byte)'H', (byte)'i', 0x00, 0x00, 0x00, 0x00, 0x00, 0x00
            ];

            actual.Should().Equal(expected);

            SfoDocument parsed = SfoReader.Read(actual);
            parsed.GetUInt32("BOOT").Should().Be(0x12345678u);
            parsed.GetString("RAW").Should().Be("AB");
            parsed.GetString("TITLE").Should().Be("Hi");
            parsed.TryGetEntry("RAW", out SfoEntry? rawEntry).Should().BeTrue();
            rawEntry!.Format.Should().Be(SfoDataFormat.Utf8Special);
        }

        #endregion
    }
}
