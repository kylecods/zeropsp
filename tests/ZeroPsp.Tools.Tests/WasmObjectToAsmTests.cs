using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

using FluentAssertions;

using Xunit;

namespace ZeroPsp.Tools.Tests
{
    public sealed class WasmObjectToAsmTests
    {
        #region Public Methods

        [Fact]
        public void Convert_InvalidMagic_ThrowsInvalidDataException()
        {
            byte[] bogus = [0x7F, 0x45, 0x4C, 0x46, 0x01, 0x01, 0x01, 0x00];

            Action act = () => _ = WasmObjectToAsm.Convert(bogus);

            act.Should().Throw<InvalidDataException>()
                .WithMessage("Input file is not a valid WebAssembly v1 object file.");
        }

        [Fact]
        public void Convert_LocationRelativeAndAbsoluteMemoryRelocations_EmitExactRelocatedWords()
        {
            byte[] wasm = BuildDataOnlyWasmObject(
                [
                    new TestSegment(".data.table", [0xAA, 0xBB, 0xCC, 0xDD, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], [new TestSymbol("table", 0u, 16u)]),
                    new TestSegment(".data.target", [1, 2, 3, 4], [new TestSymbol("target", 0u, 4u)])
                ],
                [
                    new TestRelocation(23, 0, 4u, 1u, 0), // R_WASM_MEMORY_ADDR_LOCREL_I32
                    new TestRelocation(23, 0, 8u, 1u, 8), // R_WASM_MEMORY_ADDR_LOCREL_I32
                    new TestRelocation(5, 0, 12u, 1u, -4) // R_WASM_MEMORY_ADDR_I32
                ]);

            string asm = WasmObjectToAsm.Convert(wasm);

            string expected =
                "    .set noreorder\n\n" +
                "    .section .data.table,\"aw\",@progbits\n" +
                "    .p2align 2\n" +
                "    .globl table\n" +
                "table:\n" +
                "    .byte 0xAA, 0xBB, 0xCC, 0xDD\n" +
                "    .word target - .\n" +
                "    .word target + 8 - .\n" +
                "    .word target - 4\n\n" +
                "    .section .data.target,\"aw\",@progbits\n" +
                "    .p2align 2\n" +
                "    .globl target\n" +
                "target:\n" +
                "    .byte 0x01, 0x02, 0x03, 0x04\n";

            asm.Should().Be(expected);
        }

        [Fact]
        public void Convert_MinimalDataSegmentAndTableRelocation_EmitsExactMipsAssembly()
        {
            byte[] wasm = BuildMinimalWasmObject();

            string asm = WasmObjectToAsm.Convert(wasm);

            string expected =
                "    .set noreorder\n\n" +
                "    .section .rodata.cell.sceDisplaySetMode,\"a\",@progbits\n" +
                "    .p2align 2\n" +
                "    .globl cell.sceDisplaySetMode\n" +
                "cell.sceDisplaySetMode:\n" +
                "    .word sceDisplaySetMode\n";

            asm.Should().Be(expected);
        }

        [Fact]
        public void Convert_SymbolInsideRelocationWord_ThrowsInvalidDataException()
        {
            byte[] wasm = BuildDataOnlyWasmObject(
                [
                    new TestSegment(".data.table", [0, 0, 0, 0, 0, 0, 0, 0], [new TestSymbol("table", 0u, 8u), new TestSymbol("mid", 2u, 2u)])
                ],
                [
                    new TestRelocation(5, 0, 0u, 0u, 0) // R_WASM_MEMORY_ADDR_I32
                ]);

            Action act = () => _ = WasmObjectToAsm.Convert(wasm);

            act.Should().Throw<InvalidDataException>()
                .WithMessage("WASM data symbol 'mid' at offset 0x2 of segment '.data.table' lies inside the relocation word at offset 0x0.");
        }

        [Fact]
        public void Convert_TruncatedOrOversizedSections_ThrowInvalidDataException()
        {
            byte[] missingSectionSize = [0x00, 0x61, 0x73, 0x6D, 0x01, 0x00, 0x00, 0x00, 0x0B];
            byte[] oversizedSection = [0x00, 0x61, 0x73, 0x6D, 0x01, 0x00, 0x00, 0x00, 0x0B, 0xFF, 0xFF, 0xFF, 0xFF, 0x0F];
            byte[] truncatedSegmentBytes = [0x00, 0x61, 0x73, 0x6D, 0x01, 0x00, 0x00, 0x00, 0x0B, 0x06, 0x01, 0x00, 0x41, 0x00, 0x0B, 0x08];

            Action missingSize = () => _ = WasmObjectToAsm.Convert(missingSectionSize);
            Action oversized = () => _ = WasmObjectToAsm.Convert(oversizedSection);
            Action truncatedSegment = () => _ = WasmObjectToAsm.Convert(truncatedSegmentBytes);

            missingSize.Should().Throw<InvalidDataException>()
                .WithMessage("Unexpected end of WebAssembly data while reading a byte.");
            oversized.Should().Throw<InvalidDataException>()
                .WithMessage("WebAssembly section 11 extends beyond end of file.");
            truncatedSegment.Should().Throw<InvalidDataException>()
                .WithMessage("WebAssembly field of 8 bytes extends beyond the end of its enclosing section.");
        }

        [Fact]
        public void Convert_UnsupportedRelocationWithoutAddend_IsParsedWithoutAddendAndRejectedByType()
        {
            byte[] wasm = BuildDataOnlyWasmObject(
                [
                    new TestSegment(".data.table", [0, 0, 0, 0, 0, 0, 0, 0], [new TestSymbol("table", 0u, 8u)])
                ],
                [
                    new TestRelocation(13, 0, 0u, 0u, null), // R_WASM_GLOBAL_INDEX_I32 carries no addend
                    new TestRelocation(5, 0, 4u, 0u, 0) // R_WASM_MEMORY_ADDR_I32
                ]);

            Action act = () => _ = WasmObjectToAsm.Convert(wasm);

            act.Should().Throw<InvalidDataException>()
                .WithMessage("Unsupported WASM DATA relocation type 13 for symbol 'table'.");
        }

        [Fact]
        public void Convert_ZeroFilledBssSegment_EmitsNoBitsSectionWhileInitializedSegmentsStayProgBits()
        {
            byte[] wasm = BuildDataOnlyWasmObject(
                [
                    new TestSegment(".bss.zeroed", [0, 0, 0, 0, 0, 0], [new TestSymbol("zeroed", 0u, 4u), new TestSymbol("tail", 4u, 2u)]),
                    new TestSegment(".bss.dirty", [0, 0, 0, 0, 1, 0, 0, 0], [new TestSymbol("dirty", 0u, 8u)]),
                    new TestSegment(".data.zeroed", [0, 0, 0, 0], [new TestSymbol("plain", 0u, 4u)])
                ],
                []);

            string asm = WasmObjectToAsm.Convert(wasm);

            string expected =
                "    .set noreorder\n\n" +
                "    .section .bss.zeroed,\"aw\",@nobits\n" +
                "    .p2align 2\n" +
                "    .globl zeroed\n" +
                "zeroed:\n" +
                "    .zero 4\n" +
                "    .globl tail\n" +
                "tail:\n" +
                "    .zero 2\n\n" +
                "    .section .bss.dirty,\"aw\",@progbits\n" +
                "    .p2align 2\n" +
                "    .globl dirty\n" +
                "dirty:\n" +
                "    .zero 4\n" +
                "    .byte 0x01, 0x00, 0x00, 0x00\n\n" +
                "    .section .data.zeroed,\"aw\",@progbits\n" +
                "    .p2align 2\n" +
                "    .globl plain\n" +
                "plain:\n" +
                "    .zero 4\n";

            asm.Should().Be(expected);
        }

        #endregion

        #region Private Methods

        private static byte[] BuildDataOnlyWasmObject(TestSegment[] segments, TestRelocation[] relocations)
        {
            List<byte> wasm = [0x00, 0x61, 0x73, 0x6D, 0x01, 0x00, 0x00, 0x00];

            // DATA section (id = 11): one active segment per entry, laid out back to back from address 0
            List<byte> dataPayload = [];
            WriteUleb(dataPayload, (uint)segments.Length);
            uint address = 0u;
            uint[] segmentPayloadOffsets = new uint[segments.Length];

            for (int segmentIndex = 0; segmentIndex < segments.Length; segmentIndex++)
            {
                TestSegment segment = segments[segmentIndex];
                WriteUleb(dataPayload, 0u); // active, mem 0
                dataPayload.Add(0x41); // i32.const
                dataPayload.Add((byte)address); // single-byte SLEB128 (addresses stay below 64)
                dataPayload.Add(0x0B); // end
                WriteUleb(dataPayload, (uint)segment.Bytes.Length);
                segmentPayloadOffsets[segmentIndex] = (uint)dataPayload.Count;
                dataPayload.AddRange(segment.Bytes);
                address += (uint)segment.Bytes.Length;
            }

            WriteSection(wasm, 11, dataPayload);

            // CUSTOM "linking" section (id = 0)
            List<byte> linkingPayload = [];
            WriteString(linkingPayload, "linking");
            WriteUleb(linkingPayload, 2u); // version 2

            // Sub-section 5: WASM_SEGMENT_INFO
            List<byte> segInfo = [];
            WriteUleb(segInfo, (uint)segments.Length);

            foreach (TestSegment segment in segments)
            {
                WriteString(segInfo, segment.Name);
                WriteUleb(segInfo, 2u); // p2align 2
                WriteUleb(segInfo, 0u); // flags
            }

            linkingPayload.Add(5);
            WriteUleb(linkingPayload, (uint)segInfo.Count);
            linkingPayload.AddRange(segInfo);

            // Sub-section 8: WASM_SYMBOL_TABLE with one defined global data symbol per TestSymbol
            List<byte> symTab = [];
            uint symbolCount = 0u;

            foreach (TestSegment segment in segments)
            {
                symbolCount += (uint)segment.Symbols.Length;
            }

            WriteUleb(symTab, symbolCount);

            for (int segmentIndex = 0; segmentIndex < segments.Length; segmentIndex++)
            {
                foreach (TestSymbol symbol in segments[segmentIndex].Symbols)
                {
                    symTab.Add(1); // SYMTAB_DATA
                    WriteUleb(symTab, 0u); // global
                    WriteString(symTab, symbol.Name);
                    WriteUleb(symTab, (uint)segmentIndex);
                    WriteUleb(symTab, symbol.Offset);
                    WriteUleb(symTab, symbol.Size);
                }
            }

            linkingPayload.Add(8);
            WriteUleb(linkingPayload, (uint)symTab.Count);
            linkingPayload.AddRange(symTab);

            WriteSection(wasm, 0, linkingPayload);

            if (relocations.Length > 0)
            {
                // CUSTOM "reloc.DATA" section (id = 0) targeting the DATA section (section index 0)
                List<byte> relocPayload = [];
                WriteString(relocPayload, "reloc.DATA");
                WriteUleb(relocPayload, 0u);
                WriteUleb(relocPayload, (uint)relocations.Length);

                foreach (TestRelocation relocation in relocations)
                {
                    relocPayload.Add(relocation.Type);
                    WriteUleb(relocPayload, segmentPayloadOffsets[relocation.SegmentIndex] + relocation.SegmentOffset);
                    WriteUleb(relocPayload, relocation.SymbolIndex);

                    if (relocation.Addend is int addend)
                    {
                        WriteSleb(relocPayload, addend);
                    }
                }

                WriteSection(wasm, 0, relocPayload);
            }

            return wasm.ToArray();
        }

        private static byte[] BuildMinimalWasmObject()
        {
            List<byte> wasm = [0x00, 0x61, 0x73, 0x6D, 0x01, 0x00, 0x00, 0x00];

            // IMPORT section (id = 2): 1 function import "env"."sceDisplaySetMode" type 0
            List<byte> importPayload = [];
            WriteUleb(importPayload, 1u);
            WriteString(importPayload, "env");
            WriteString(importPayload, "sceDisplaySetMode");
            importPayload.Add(0x00); // func
            WriteUleb(importPayload, 0u);
            WriteSection(wasm, 2, importPayload);

            // DATA section (id = 11): 1 active segment at i32.const 0 with 4 zero bytes
            List<byte> dataPayload = [];
            WriteUleb(dataPayload, 1u);
            WriteUleb(dataPayload, 0u); // active, mem 0
            dataPayload.Add(0x41); // i32.const
            dataPayload.Add(0x00); // 0
            dataPayload.Add(0x0B); // end
            WriteUleb(dataPayload, 4u);
            uint relocOffset = (uint)dataPayload.Count;
            dataPayload.AddRange([0x00, 0x00, 0x00, 0x00]);
            WriteSection(wasm, 11, dataPayload);

            // CUSTOM "linking" section (id = 0)
            List<byte> linkingPayload = [];
            WriteString(linkingPayload, "linking");
            WriteUleb(linkingPayload, 2u); // version 2

            // Sub-section 5: WASM_SEGMENT_INFO
            List<byte> segInfo = [];
            WriteUleb(segInfo, 1u);
            WriteString(segInfo, ".rodata.cell.sceDisplaySetMode");
            WriteUleb(segInfo, 2u); // p2align 2
            WriteUleb(segInfo, 0u); // flags
            linkingPayload.Add(5);
            WriteUleb(linkingPayload, (uint)segInfo.Count);
            linkingPayload.AddRange(segInfo);

            // Sub-section 8: WASM_SYMBOL_TABLE
            List<byte> symTab = [];
            WriteUleb(symTab, 2u);
            // sym 0: undefined function import 0
            symTab.Add(0); // SYMTAB_FUNCTION
            WriteUleb(symTab, 0x10u); // UNDEFINED
            WriteUleb(symTab, 0u); // import index 0
            // sym 1: defined data symbol cell.sceDisplaySetMode at seg 0, offset 0, size 4
            symTab.Add(1); // SYMTAB_DATA
            WriteUleb(symTab, 0u); // global
            WriteString(symTab, "cell.sceDisplaySetMode");
            WriteUleb(symTab, 0u); // segment 0
            WriteUleb(symTab, 0u); // offset 0
            WriteUleb(symTab, 4u); // size 4
            linkingPayload.Add(8);
            WriteUleb(linkingPayload, (uint)symTab.Count);
            linkingPayload.AddRange(symTab);

            WriteSection(wasm, 0, linkingPayload);

            // CUSTOM "reloc.DATA" section (id = 0)
            List<byte> relocPayload = [];
            WriteString(relocPayload, "reloc.DATA");
            WriteUleb(relocPayload, 1u); // section index
            WriteUleb(relocPayload, 1u); // count
            relocPayload.Add(2); // R_WASM_TABLE_INDEX_I32
            WriteUleb(relocPayload, relocOffset);
            WriteUleb(relocPayload, 0u); // sym 0 = sceDisplaySetMode
            WriteSection(wasm, 0, relocPayload);

            return wasm.ToArray();
        }

        private static void WriteSection(List<byte> dest, byte id, List<byte> payload)
        {
            dest.Add(id);
            WriteUleb(dest, (uint)payload.Count);
            dest.AddRange(payload);
        }

        private static void WriteSleb(List<byte> dest, int value)
        {
            bool more = true;

            while (more)
            {
                byte b = (byte)(value & 0x7F);
                value >>= 7;
                more = !((value == 0 && (b & 0x40) == 0) || (value == -1 && (b & 0x40) != 0));

                if (more)
                {
                    b |= 0x80;
                }

                dest.Add(b);
            }
        }

        private static void WriteString(List<byte> dest, string value)
        {
            byte[] utf8 = Encoding.UTF8.GetBytes(value);
            WriteUleb(dest, (uint)utf8.Length);
            dest.AddRange(utf8);
        }

        private static void WriteUleb(List<byte> dest, uint value)
        {
            do
            {
                byte b = (byte)(value & 0x7Fu);
                value >>= 7;

                if (value != 0u)
                {
                    b |= 0x80;
                }

                dest.Add(b);
            }
            while (value != 0u);
        }

        #endregion

        #region Nested Types

        private sealed record TestRelocation(byte Type, int SegmentIndex, uint SegmentOffset, uint SymbolIndex, int? Addend);

        private sealed record TestSegment(string Name, byte[] Bytes, TestSymbol[] Symbols);

        private sealed record TestSymbol(string Name, uint Offset, uint Size);

        #endregion
    }
}
