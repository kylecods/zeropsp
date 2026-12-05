using System;
using System.Buffers.Binary;
using System.IO;

using FluentAssertions;

using Xunit;

namespace ZeroPsp.Tools.Tests
{
    public sealed class PrxGeneratorTests
    {
        #region Public Methods

        [Fact]
        public void Convert_InvalidInputs_ThrowsExactInvalidDataException()
        {
            Action tooSmall = static () => _ = PrxGenerator.Convert(new byte[16]);
            tooSmall.Should().Throw<InvalidDataException>()
                .WithMessage("ELF image is too small (16 bytes; minimum 52 bytes).");

            byte[] badMagic = SyntheticElfBuilder.BuildMipsElf();
            badMagic[0] = 0x00;
            Action actBadMagic = () => _ = PrxGenerator.Convert(badMagic);
            actBadMagic.Should().Throw<InvalidDataException>()
                .WithMessage("Invalid ELF magic: 0x464C4500 (expected 0x464C457F).");

            byte[] elf64 = SyntheticElfBuilder.BuildMipsElf(elfClass: 2);
            Action actElf64 = () => _ = PrxGenerator.Convert(elf64);
            actElf64.Should().Throw<InvalidDataException>()
                .WithMessage("Unsupported ELF class 2; only 32-bit ELF (ELFCLASS32 = 1) is supported.");

            byte[] bigEndian = SyntheticElfBuilder.BuildMipsElf(elfData: 2);
            Action actBigEndian = () => _ = PrxGenerator.Convert(bigEndian);
            actBigEndian.Should().Throw<InvalidDataException>()
                .WithMessage("Unsupported ELF byte order 2; only little-endian ELF (ELFDATA2LSB = 1) is supported.");

            byte[] nonMips = SyntheticElfBuilder.BuildMipsElf(machine: 62);
            Action actNonMips = () => _ = PrxGenerator.Convert(nonMips);
            actNonMips.Should().Throw<InvalidDataException>()
                .WithMessage("Unsupported ELF machine 62; expected EM_MIPS (8).");

            byte[] noModInfo = SyntheticElfBuilder.BuildMipsElf(includeModuleInfo: false);
            Action actNoModInfo = () => _ = PrxGenerator.Convert(noModInfo);
            actNoModInfo.Should().Throw<InvalidDataException>()
                .WithMessage("ELF binary is missing required '.rodata.sceModuleInfo' section.");

            byte[] emptyModName = SyntheticElfBuilder.BuildMipsElf(moduleName: string.Empty);
            Action actEmptyModName = () => _ = PrxGenerator.Convert(emptyModName);
            actEmptyModName.Should().Throw<InvalidDataException>()
                .WithMessage("Section '.rodata.sceModuleInfo' contains an empty or unterminated module name.");

            byte[] noLoad = SyntheticElfBuilder.BuildMipsElf(includeLoadSegment: false);
            Action actNoLoad = () => _ = PrxGenerator.Convert(noLoad);
            actNoLoad.Should().Throw<InvalidDataException>()
                .WithMessage("ELF binary contains no PT_LOAD program headers; at least one PT_LOAD segment is required for PSP PRX.");

            byte[] overlappingPhoff = SyntheticElfBuilder.BuildMipsElf(customPhoff: 0u);
            Action actOverlappingPhoff = () => _ = PrxGenerator.Convert(overlappingPhoff);
            actOverlappingPhoff.Should().Throw<InvalidDataException>()
                .WithMessage("ELF e_phoff (0) overlaps the ELF header (minimum 52).");

            byte[] strongUndef = SyntheticElfBuilder.BuildMipsElf(includeStrongUndefinedReloc: true);
            Action actStrongUndef = () => _ = PrxGenerator.Convert(strongUndef);
            actStrongUndef.Should().Throw<InvalidDataException>()
                .WithMessage("Relocation in '.rel.text' references undefined strong symbol 'missing_strong' (index 5).");

            byte[] relaAlloc = SyntheticElfBuilder.BuildMipsElf(useRelaOnText: true);
            Action actRelaAlloc = () => _ = PrxGenerator.Convert(relaAlloc);
            actRelaAlloc.Should().Throw<InvalidDataException>()
                .WithMessage("ELF relocation section '.rela.text' uses SHT_RELA, which is not supported for PSP PRX; link with SHT_REL.");

            byte[] rel32 = SyntheticElfBuilder.BuildMipsElf(useRel32InText: true);
            Action actRel32 = () => _ = PrxGenerator.Convert(rel32);
            actRel32.Should().Throw<InvalidDataException>()
                .WithMessage("Unsupported MIPS relocation type 3 in section '.rel.text' at index 6.");
        }

        [Fact]
        public void Convert_KernelModuleAndBssEndAbsSymbol_SetsKernelBitAndPreservesRelocation()
        {
            byte[] elf = SyntheticElfBuilder.BuildMipsElf(
                moduleName: "KernelMod",
                moduleAttributes: 0x1000,
                baseVaddr: 0x00000000u,
                includeBssEndAbsReloc: true);

            byte[] prx = PrxGenerator.Convert(elf);

            uint ePhoff = BinaryPrimitives.ReadUInt32LittleEndian(prx.AsSpan(28, 4));
            uint eShoff = BinaryPrimitives.ReadUInt32LittleEndian(prx.AsSpan(32, 4));
            ushort ePhnum = BinaryPrimitives.ReadUInt16LittleEndian(prx.AsSpan(44, 2));

            ePhnum.Should().Be(2);

            uint moduleInfoFileOffset = BinaryPrimitives.ReadUInt32LittleEndian(prx.AsSpan((int)eShoff + (2 * 40) + 16, 4));
            uint firstLoadPaddr = BinaryPrimitives.ReadUInt32LittleEndian(prx.AsSpan((int)ePhoff + 12, 4));

            firstLoadPaddr.Should().Be(0x80000000u | moduleInfoFileOffset);

            int relTextShdrOffset = (int)eShoff + (3 * 40);
            uint relTextOffset = BinaryPrimitives.ReadUInt32LittleEndian(prx.AsSpan(relTextShdrOffset + 16, 4));
            uint relTextSize = BinaryPrimitives.ReadUInt32LittleEndian(prx.AsSpan(relTextShdrOffset + 20, 4));
            relTextSize.Should().Be(40u);

            uint bssEndRelocOffset = BinaryPrimitives.ReadUInt32LittleEndian(prx.AsSpan((int)relTextOffset + 32, 4));
            uint bssEndRelocInfo = BinaryPrimitives.ReadUInt32LittleEndian(prx.AsSpan((int)relTextOffset + 36, 4));
            bssEndRelocOffset.Should().Be(8u);
            bssEndRelocInfo.Should().Be(5u);

            int prxRelocPhdrOffset = (int)ePhoff + 32;
            BinaryPrimitives.ReadUInt32LittleEndian(prx.AsSpan(prxRelocPhdrOffset, 4)).Should().Be(PrxGenerator.PtPrxReloc);
            BinaryPrimitives.ReadUInt32LittleEndian(prx.AsSpan(prxRelocPhdrOffset + 4, 4)).Should().Be(relTextOffset);
            BinaryPrimitives.ReadUInt32LittleEndian(prx.AsSpan(prxRelocPhdrOffset + 16, 4)).Should().Be(40u);
        }

        [Fact]
        public void Convert_NonContiguousRelocationSections_ConsolidatesIntoContiguousPtPrxRelocTable()
        {
            byte[] elf = SyntheticElfBuilder.BuildMipsElf(
                moduleName: "MultiReloc",
                includeSecondAllocRelocSection: true);

            byte[] prx = PrxGenerator.Convert(elf);

            uint ePhoff = BinaryPrimitives.ReadUInt32LittleEndian(prx.AsSpan(28, 4));
            uint eShoff = BinaryPrimitives.ReadUInt32LittleEndian(prx.AsSpan(32, 4));
            ushort ePhnum = BinaryPrimitives.ReadUInt16LittleEndian(prx.AsSpan(44, 2));

            ePhnum.Should().Be(2);

            uint relTextOffset = BinaryPrimitives.ReadUInt32LittleEndian(prx.AsSpan((int)eShoff + (4 * 40) + 16, 4));
            uint relTextSize = BinaryPrimitives.ReadUInt32LittleEndian(prx.AsSpan((int)eShoff + (4 * 40) + 20, 4));
            uint relDataOffset = BinaryPrimitives.ReadUInt32LittleEndian(prx.AsSpan((int)eShoff + (5 * 40) + 16, 4));
            uint relDataSize = BinaryPrimitives.ReadUInt32LittleEndian(prx.AsSpan((int)eShoff + (5 * 40) + 20, 4));

            relTextSize.Should().Be(32u);
            relDataSize.Should().Be(8u);
            relDataOffset.Should().Be(relTextOffset + relTextSize);

            int prxRelocPhdrOffset = (int)ePhoff + 32;
            BinaryPrimitives.ReadUInt32LittleEndian(prx.AsSpan(prxRelocPhdrOffset, 4)).Should().Be(PrxGenerator.PtPrxReloc);
            BinaryPrimitives.ReadUInt32LittleEndian(prx.AsSpan(prxRelocPhdrOffset + 4, 4)).Should().Be(relTextOffset);
            BinaryPrimitives.ReadUInt32LittleEndian(prx.AsSpan(prxRelocPhdrOffset + 16, 4)).Should().Be(40u);
        }

        [Fact]
        public void Convert_ValidMipsExecElf_ProducesExactPrxHeaderPaddrPtPrxRelocAndRelocations()
        {
            byte[] elf = SyntheticElfBuilder.BuildMipsElf(
                elfType: SyntheticElfBuilder.EtExec,
                includeModuleInfo: true,
                includeLoadSegment: true,
                moduleName: "ZeroPspHello",
                baseVaddr: 0x08804000u);

            byte[] prx = PrxGenerator.Convert(elf);

            ushort eType = BinaryPrimitives.ReadUInt16LittleEndian(prx.AsSpan(16, 2));
            eType.Should().Be(0xFFA0);

            uint ePhoff = BinaryPrimitives.ReadUInt32LittleEndian(prx.AsSpan(28, 4));
            uint eShoff = BinaryPrimitives.ReadUInt32LittleEndian(prx.AsSpan(32, 4));
            ushort ePhnum = BinaryPrimitives.ReadUInt16LittleEndian(prx.AsSpan(44, 2));
            ushort eShnum = BinaryPrimitives.ReadUInt16LittleEndian(prx.AsSpan(48, 2));

            ePhnum.Should().Be(2);

            uint moduleInfoFileOffset = BinaryPrimitives.ReadUInt32LittleEndian(prx.AsSpan((int)eShoff + (2 * 40) + 16, 4));
            uint firstLoadPaddr = BinaryPrimitives.ReadUInt32LittleEndian(prx.AsSpan((int)ePhoff + 12, 4));

            moduleInfoFileOffset.Should().Be(132u);
            firstLoadPaddr.Should().Be(moduleInfoFileOffset);

            int relTextShdrOffset = (int)eShoff + (3 * 40);
            uint relTextType = BinaryPrimitives.ReadUInt32LittleEndian(prx.AsSpan(relTextShdrOffset + 4, 4));
            uint relTextOffset = BinaryPrimitives.ReadUInt32LittleEndian(prx.AsSpan(relTextShdrOffset + 16, 4));
            uint relTextSize = BinaryPrimitives.ReadUInt32LittleEndian(prx.AsSpan(relTextShdrOffset + 20, 4));
            uint relTextLink = BinaryPrimitives.ReadUInt32LittleEndian(prx.AsSpan(relTextShdrOffset + 24, 4));

            relTextType.Should().Be(0x700000A0u);
            relTextSize.Should().Be(32u);
            relTextLink.Should().Be(0u);

            int prxRelocPhdrOffset = (int)ePhoff + 32;
            BinaryPrimitives.ReadUInt32LittleEndian(prx.AsSpan(prxRelocPhdrOffset, 4)).Should().Be(PrxGenerator.PtPrxReloc);
            BinaryPrimitives.ReadUInt32LittleEndian(prx.AsSpan(prxRelocPhdrOffset + 4, 4)).Should().Be(relTextOffset);
            BinaryPrimitives.ReadUInt32LittleEndian(prx.AsSpan(prxRelocPhdrOffset + 8, 4)).Should().Be(0u);
            BinaryPrimitives.ReadUInt32LittleEndian(prx.AsSpan(prxRelocPhdrOffset + 12, 4)).Should().Be(0u);
            BinaryPrimitives.ReadUInt32LittleEndian(prx.AsSpan(prxRelocPhdrOffset + 16, 4)).Should().Be(32u);
            BinaryPrimitives.ReadUInt32LittleEndian(prx.AsSpan(prxRelocPhdrOffset + 20, 4)).Should().Be(0u);
            BinaryPrimitives.ReadUInt32LittleEndian(prx.AsSpan(prxRelocPhdrOffset + 24, 4)).Should().Be(4u);
            BinaryPrimitives.ReadUInt32LittleEndian(prx.AsSpan(prxRelocPhdrOffset + 28, 4)).Should().Be(4u);

            (uint Offset, uint Info)[] expectedRelocs =
            [
                (0u, 2u),
                (4u, 4u),
                (8u, 5u),
                (12u, 6u)
            ];

            for (int i = 0; i < expectedRelocs.Length; i++)
            {
                int pos = (int)relTextOffset + (i * 8);
                uint rOffset = BinaryPrimitives.ReadUInt32LittleEndian(prx.AsSpan(pos, 4));
                uint rInfo = BinaryPrimitives.ReadUInt32LittleEndian(prx.AsSpan(pos + 4, 4));
                rOffset.Should().Be(expectedRelocs[i].Offset);
                rInfo.Should().Be(expectedRelocs[i].Info);
            }

            prx.AsSpan((int)relTextOffset + 32, 16).ToArray().Should().Equal(new byte[16]);

            int relDebugShdrOffset = (int)eShoff + (5 * 40);
            uint relDebugType = BinaryPrimitives.ReadUInt32LittleEndian(prx.AsSpan(relDebugShdrOffset + 4, 4));
            relDebugType.Should().Be(9u);
            eShnum.Should().Be(9);
        }

        [Fact]
        public void Convert_ValidMipsRelElf_ComputesVirtualOffsetFromTargetSection()
        {
            byte[] elf = SyntheticElfBuilder.BuildMipsElf(
                elfType: SyntheticElfBuilder.EtRel,
                includeModuleInfo: true,
                includeLoadSegment: true,
                moduleName: "Relocatable",
                baseVaddr: 0x00000000u);

            byte[] prx = PrxGenerator.Convert(elf);

            ushort eType = BinaryPrimitives.ReadUInt16LittleEndian(prx.AsSpan(16, 2));
            eType.Should().Be(0xFFA0);

            uint eShoff = BinaryPrimitives.ReadUInt32LittleEndian(prx.AsSpan(32, 4));
            int relTextShdrOffset = (int)eShoff + (3 * 40);
            uint relTextType = BinaryPrimitives.ReadUInt32LittleEndian(prx.AsSpan(relTextShdrOffset + 4, 4));
            uint relTextOffset = BinaryPrimitives.ReadUInt32LittleEndian(prx.AsSpan(relTextShdrOffset + 16, 4));
            uint relTextSize = BinaryPrimitives.ReadUInt32LittleEndian(prx.AsSpan(relTextShdrOffset + 20, 4));

            relTextType.Should().Be(0x700000A0u);
            relTextSize.Should().Be(32u);

            BinaryPrimitives.ReadUInt32LittleEndian(prx.AsSpan((int)relTextOffset, 4)).Should().Be(0u);
            BinaryPrimitives.ReadUInt32LittleEndian(prx.AsSpan((int)relTextOffset + 8, 4)).Should().Be(4u);
            BinaryPrimitives.ReadUInt32LittleEndian(prx.AsSpan((int)relTextOffset + 16, 4)).Should().Be(8u);
            BinaryPrimitives.ReadUInt32LittleEndian(prx.AsSpan((int)relTextOffset + 24, 4)).Should().Be(12u);
        }

        #endregion
    }
}
