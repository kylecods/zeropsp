using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace ZeroPsp.Tools.Tests
{
    internal static class SyntheticElfBuilder
    {
        #region Fields

        public const ushort EmMips = 8;
        public const ushort EtExec = 2;
        public const ushort EtRel = 1;
        public const uint PtLoad = 1u;
        public const uint RelMips26 = 4u;
        public const uint RelMips32 = 2u;
        public const uint RelMipsHi16 = 5u;
        public const uint RelMipsLo16 = 6u;
        public const uint RelMipsNone = 0u;
        public const uint RelMipsRel32 = 3u;
        public const uint ShfAlloc = 0x2u;
        public const uint ShfExecInstr = 0x4u;
        public const ushort ShnAbs = 0xFFF1;
        public const ushort ShnUndef = 0;
        public const uint ShtProgBits = 1u;
        public const uint ShtRel = 9u;
        public const uint ShtRela = 4u;
        public const uint ShtStrTab = 3u;
        public const uint ShtSymTab = 2u;
        public const byte StbGlobal = 1;
        public const byte StbLocal = 0;
        public const byte StbWeak = 2;

        #endregion

        #region Public Methods

        public static byte[] BuildMipsElf(
            ushort elfType = EtExec,
            bool includeModuleInfo = true,
            bool includeLoadSegment = true,
            string moduleName = "ZeroPspTest",
            ushort moduleAttributes = 0x0000,
            uint baseVaddr = 0x00000000u,
            byte elfClass = 1,
            byte elfData = 1,
            ushort machine = EmMips,
            bool includeStrongUndefinedReloc = false,
            bool includeBssEndAbsReloc = false,
            bool useRelaOnText = false,
            bool useRel32InText = false,
            bool includeSecondAllocRelocSection = false,
            uint customPhoff = 52u)
        {
            using MemoryStream ms = new();

            byte[] textBytes =
            [
                0x00, 0x00, 0x00, 0x00,
                0x00, 0x00, 0x00, 0x0C,
                0x00, 0x00, 0x02, 0x3C,
                0x00, 0x00, 0x42, 0x24
            ];

            byte[] dataBytes = [0x01, 0x02, 0x03, 0x04];
            byte[] modInfoBytes = BuildModuleInfoBytes(moduleName, moduleAttributes, baseVaddr);
            byte[] debugBytes = [0xDE, 0xAD, 0xBE, 0xEF];

            int phdrCount = includeLoadSegment ? 1 : 0;
            uint phoff = phdrCount > 0 ? customPhoff : 0u;
            uint cursor = 52u + (uint)(phdrCount * 32);

            uint textOffset = cursor;
            uint textAddr = baseVaddr;
            cursor += (uint)textBytes.Length;

            uint modInfoOffset = cursor;
            uint modInfoAddr = baseVaddr + (cursor - textOffset);

            if (includeModuleInfo)
            {
                cursor += (uint)modInfoBytes.Length;
            }

            uint dataOffset = cursor;
            uint dataAddr = baseVaddr + (cursor - textOffset);

            if (includeSecondAllocRelocSection)
            {
                cursor += (uint)dataBytes.Length;
            }

            uint loadFileSize = cursor - textOffset;
            uint loadMemSize = loadFileSize + 0x100u;
            uint bssEndAddr = textAddr + loadMemSize;

            List<string> strtabStrings = [string.Empty, "_start", "Program_Main", "_gp", "weak_unused", "missing_strong", "__bss_end"];
            byte[] strtabBytes = BuildStringTable(strtabStrings, out Dictionary<string, uint> strOffsets);

            byte[] symtabBytes = BuildSymbolTable(
                strOffsets,
                [
                    new SymbolDef(string.Empty, 0u, StbLocal, ShnUndef),
                    new SymbolDef("_start", baseVaddr, StbGlobal, 1),
                    new SymbolDef("Program_Main", baseVaddr + 4u, StbGlobal, 1),
                    new SymbolDef("_gp", baseVaddr + 0x8000u, StbGlobal, ShnAbs),
                    new SymbolDef("weak_unused", 0u, StbWeak, ShnUndef),
                    new SymbolDef("missing_strong", 0u, StbGlobal, ShnUndef),
                    new SymbolDef("__bss_end", bssEndAddr, StbGlobal, ShnAbs)
                ]);

            List<string> shNames = [string.Empty, ".text"];

            if (includeModuleInfo)
            {
                shNames.Add(".rodata.sceModuleInfo");
            }

            if (includeSecondAllocRelocSection)
            {
                shNames.Add(".data");
                shNames.Add(".rel.data");
            }

            shNames.Add(useRelaOnText ? ".rela.text" : ".rel.text");
            shNames.Add(".debug_info");
            shNames.Add(".rel.debug_info");
            shNames.Add(".symtab");
            shNames.Add(".strtab");
            shNames.Add(".shstrtab");

            byte[] shstrtabBytes = BuildStringTable(shNames, out Dictionary<string, uint> shNameOffsets);

            uint relTextAddrBase = elfType == EtRel ? 0u : textAddr;
            List<RelocDef> textRelocs =
            [
                new RelocDef(relTextAddrBase + 0u, 1u, RelMips32),
                new RelocDef(relTextAddrBase + 4u, 2u, RelMips26),
                new RelocDef(relTextAddrBase + 8u, 3u, RelMipsHi16),
                new RelocDef(relTextAddrBase + 12u, 3u, RelMipsLo16),
                new RelocDef(relTextAddrBase + 0u, 1u, RelMipsNone),
                new RelocDef(relTextAddrBase + 0u, 4u, RelMips32)
            ];

            if (includeStrongUndefinedReloc)
            {
                textRelocs.Add(new RelocDef(relTextAddrBase + 0u, 5u, RelMips32));
            }

            if (includeBssEndAbsReloc)
            {
                textRelocs.Add(new RelocDef(relTextAddrBase + 8u, 6u, RelMipsHi16));
            }

            if (useRel32InText)
            {
                textRelocs.Add(new RelocDef(relTextAddrBase + 0u, 1u, RelMipsRel32));
            }

            byte[] relTextBytes = useRelaOnText
                ? BuildRelaTable(textRelocs)
                : BuildRelocationTable(textRelocs.ToArray());

            uint relTextOffset = cursor;
            cursor += (uint)relTextBytes.Length;

            uint debugOffset = cursor;
            cursor += (uint)debugBytes.Length;

            byte[] relDataBytes = includeSecondAllocRelocSection
                ? BuildRelocationTable([new RelocDef(dataAddr, 1u, RelMips32)])
                : [];
            uint relDataOffset = cursor;
            cursor += (uint)relDataBytes.Length;

            byte[] relDebugBytes = BuildRelocationTable(
            [
                new RelocDef(0u, 1u, RelMips32)
            ]);
            uint relDebugOffset = cursor;
            cursor += (uint)relDebugBytes.Length;

            uint symtabOffset = cursor;
            cursor += (uint)symtabBytes.Length;

            uint strtabOffset = cursor;
            cursor += (uint)strtabBytes.Length;

            uint shstrtabOffset = cursor;
            cursor += (uint)shstrtabBytes.Length;

            uint shoff = cursor;

            List<SectionDef> sections =
            [
                new SectionDef(shNameOffsets[string.Empty], 0u, 0u, 0u, 0u, 0u, 0u, 0u, 0u, 0u),
                new SectionDef(shNameOffsets[".text"], ShtProgBits, ShfAlloc | ShfExecInstr, textAddr, textOffset, (uint)textBytes.Length, 0u, 0u, 4u, 0u)
            ];

            if (includeModuleInfo)
            {
                sections.Add(new SectionDef(shNameOffsets[".rodata.sceModuleInfo"], ShtProgBits, ShfAlloc, modInfoAddr, modInfoOffset, (uint)modInfoBytes.Length, 0u, 0u, 4u, 0u));
            }

            uint dataSectionIndex = (uint)sections.Count;

            if (includeSecondAllocRelocSection)
            {
                sections.Add(new SectionDef(shNameOffsets[".data"], ShtProgBits, ShfAlloc, dataAddr, dataOffset, (uint)dataBytes.Length, 0u, 0u, 4u, 0u));
            }

            int relCountOffset = includeSecondAllocRelocSection ? 1 : 0;
            uint symtabIndex = (uint)(sections.Count + 3 + relCountOffset);
            uint strtabIndex = symtabIndex + 1u;
            uint shstrtabIndex = symtabIndex + 2u;
            uint debugSectionIndex = (uint)(sections.Count + 1 + relCountOffset);

            sections.Add(new SectionDef(
                shNameOffsets[useRelaOnText ? ".rela.text" : ".rel.text"],
                useRelaOnText ? ShtRela : ShtRel,
                0u,
                0u,
                relTextOffset,
                (uint)relTextBytes.Length,
                symtabIndex,
                1u,
                4u,
                useRelaOnText ? 12u : 8u));

            if (includeSecondAllocRelocSection)
            {
                sections.Add(new SectionDef(shNameOffsets[".rel.data"], ShtRel, 0u, 0u, relDataOffset, (uint)relDataBytes.Length, symtabIndex, dataSectionIndex, 4u, 8u));
            }

            sections.Add(new SectionDef(shNameOffsets[".debug_info"], ShtProgBits, 0u, 0u, debugOffset, (uint)debugBytes.Length, 0u, 0u, 1u, 0u));
            sections.Add(new SectionDef(shNameOffsets[".rel.debug_info"], ShtRel, 0u, 0u, relDebugOffset, (uint)relDebugBytes.Length, symtabIndex, debugSectionIndex, 4u, 8u));
            sections.Add(new SectionDef(shNameOffsets[".symtab"], ShtSymTab, 0u, 0u, symtabOffset, (uint)symtabBytes.Length, strtabIndex, 1u, 4u, 16u));
            sections.Add(new SectionDef(shNameOffsets[".strtab"], ShtStrTab, 0u, 0u, strtabOffset, (uint)strtabBytes.Length, 0u, 0u, 1u, 0u));
            sections.Add(new SectionDef(shNameOffsets[".shstrtab"], ShtStrTab, 0u, 0u, shstrtabOffset, (uint)shstrtabBytes.Length, 0u, 0u, 1u, 0u));

            byte[] ehdr = new byte[52];
            ehdr[0] = 0x7F;
            ehdr[1] = (byte)'E';
            ehdr[2] = (byte)'L';
            ehdr[3] = (byte)'F';
            ehdr[4] = elfClass;
            ehdr[5] = elfData;
            ehdr[6] = 1;
            BinaryPrimitives.WriteUInt16LittleEndian(ehdr.AsSpan(16, 2), elfType);
            BinaryPrimitives.WriteUInt16LittleEndian(ehdr.AsSpan(18, 2), machine);
            BinaryPrimitives.WriteUInt32LittleEndian(ehdr.AsSpan(20, 4), 1u);
            BinaryPrimitives.WriteUInt32LittleEndian(ehdr.AsSpan(24, 4), textAddr);
            BinaryPrimitives.WriteUInt32LittleEndian(ehdr.AsSpan(28, 4), phoff);
            BinaryPrimitives.WriteUInt32LittleEndian(ehdr.AsSpan(32, 4), shoff);
            BinaryPrimitives.WriteUInt16LittleEndian(ehdr.AsSpan(40, 2), 52);
            BinaryPrimitives.WriteUInt16LittleEndian(ehdr.AsSpan(42, 2), (ushort)(phdrCount > 0 ? 32 : 0));
            BinaryPrimitives.WriteUInt16LittleEndian(ehdr.AsSpan(44, 2), (ushort)phdrCount);
            BinaryPrimitives.WriteUInt16LittleEndian(ehdr.AsSpan(46, 2), 40);
            BinaryPrimitives.WriteUInt16LittleEndian(ehdr.AsSpan(48, 2), (ushort)sections.Count);
            BinaryPrimitives.WriteUInt16LittleEndian(ehdr.AsSpan(50, 2), (ushort)shstrtabIndex);
            ms.Write(ehdr);

            if (includeLoadSegment)
            {
                byte[] phdr = new byte[32];
                BinaryPrimitives.WriteUInt32LittleEndian(phdr.AsSpan(0, 4), PtLoad);
                BinaryPrimitives.WriteUInt32LittleEndian(phdr.AsSpan(4, 4), textOffset);
                BinaryPrimitives.WriteUInt32LittleEndian(phdr.AsSpan(8, 4), textAddr);
                BinaryPrimitives.WriteUInt32LittleEndian(phdr.AsSpan(12, 4), 0u);
                BinaryPrimitives.WriteUInt32LittleEndian(phdr.AsSpan(16, 4), loadFileSize);
                BinaryPrimitives.WriteUInt32LittleEndian(phdr.AsSpan(20, 4), loadMemSize);
                BinaryPrimitives.WriteUInt32LittleEndian(phdr.AsSpan(24, 4), 7u);
                BinaryPrimitives.WriteUInt32LittleEndian(phdr.AsSpan(28, 4), 16u);
                ms.Write(phdr);
            }

            ms.Write(textBytes);

            if (includeModuleInfo)
            {
                ms.Write(modInfoBytes);
            }

            if (includeSecondAllocRelocSection)
            {
                ms.Write(dataBytes);
            }

            ms.Write(relTextBytes);
            ms.Write(debugBytes);

            if (includeSecondAllocRelocSection)
            {
                ms.Write(relDataBytes);
            }

            ms.Write(relDebugBytes);
            ms.Write(symtabBytes);
            ms.Write(strtabBytes);
            ms.Write(shstrtabBytes);

            for (int i = 0; i < sections.Count; i++)
            {
                SectionDef sec = sections[i];
                byte[] shdr = new byte[40];
                BinaryPrimitives.WriteUInt32LittleEndian(shdr.AsSpan(0, 4), sec.NameOffset);
                BinaryPrimitives.WriteUInt32LittleEndian(shdr.AsSpan(4, 4), sec.Type);
                BinaryPrimitives.WriteUInt32LittleEndian(shdr.AsSpan(8, 4), sec.Flags);
                BinaryPrimitives.WriteUInt32LittleEndian(shdr.AsSpan(12, 4), sec.Addr);
                BinaryPrimitives.WriteUInt32LittleEndian(shdr.AsSpan(16, 4), sec.Offset);
                BinaryPrimitives.WriteUInt32LittleEndian(shdr.AsSpan(20, 4), sec.Size);
                BinaryPrimitives.WriteUInt32LittleEndian(shdr.AsSpan(24, 4), sec.Link);
                BinaryPrimitives.WriteUInt32LittleEndian(shdr.AsSpan(28, 4), sec.Info);
                BinaryPrimitives.WriteUInt32LittleEndian(shdr.AsSpan(32, 4), sec.Align);
                BinaryPrimitives.WriteUInt32LittleEndian(shdr.AsSpan(36, 4), sec.EntSize);
                ms.Write(shdr);
            }

            return ms.ToArray();
        }

        #endregion

        #region Private Methods

        private static byte[] BuildModuleInfoBytes(string moduleName, ushort moduleAttributes, uint baseVaddr)
        {
            byte[] data = new byte[52];
            BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(0, 2), moduleAttributes);
            data[2] = 0;
            data[3] = 1;

            if (!string.IsNullOrWhiteSpace(moduleName))
            {
                byte[] nameBytes = Encoding.ASCII.GetBytes(moduleName);
                int copyLen = Math.Min(nameBytes.Length, 27);
                nameBytes.AsSpan(0, copyLen).CopyTo(data.AsSpan(4, 28));
            }

            BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(32, 4), baseVaddr + 0x8000u);
            BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(36, 4), baseVaddr + 0x20u);
            BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(40, 4), baseVaddr + 0x30u);
            BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(44, 4), baseVaddr + 0x30u);
            BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(48, 4), baseVaddr + 0x44u);

            return data;
        }

        private static byte[] BuildRelaTable(List<RelocDef> relocs)
        {
            byte[] data = new byte[relocs.Count * 12];

            for (int i = 0; i < relocs.Count; i++)
            {
                int pos = i * 12;
                BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(pos, 4), relocs[i].Offset);
                uint info = (relocs[i].SymbolIndex << 8) | (relocs[i].Type & 0xFFu);
                BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(pos + 4, 4), info);
            }

            return data;
        }

        private static byte[] BuildRelocationTable(RelocDef[] relocs)
        {
            byte[] data = new byte[relocs.Length * 8];

            for (int i = 0; i < relocs.Length; i++)
            {
                int pos = i * 8;
                BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(pos, 4), relocs[i].Offset);
                uint info = (relocs[i].SymbolIndex << 8) | (relocs[i].Type & 0xFFu);
                BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(pos + 4, 4), info);
            }

            return data;
        }

        private static byte[] BuildStringTable(List<string> strings, out Dictionary<string, uint> offsets)
        {
            offsets = new Dictionary<string, uint>(StringComparer.Ordinal);
            using MemoryStream ms = new();

            for (int i = 0; i < strings.Count; i++)
            {
                string value = strings[i];
                offsets[value] = (uint)ms.Position;
                byte[] bytes = Encoding.UTF8.GetBytes(value);
                ms.Write(bytes);
                ms.WriteByte(0);
            }

            return ms.ToArray();
        }

        private static byte[] BuildSymbolTable(Dictionary<string, uint> strOffsets, SymbolDef[] symbols)
        {
            byte[] data = new byte[symbols.Length * 16];

            for (int i = 0; i < symbols.Length; i++)
            {
                int pos = i * 16;
                BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(pos, 4), strOffsets[symbols[i].Name]);
                BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(pos + 4, 4), symbols[i].Value);
                data[pos + 12] = (byte)(symbols[i].Binding << 4);
                BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(pos + 14, 2), symbols[i].SectionIndex);
            }

            return data;
        }

        #endregion
    }

    internal readonly record struct RelocDef(uint Offset, uint SymbolIndex, uint Type);

    internal readonly record struct SectionDef(
        uint NameOffset,
        uint Type,
        uint Flags,
        uint Addr,
        uint Offset,
        uint Size,
        uint Link,
        uint Info,
        uint Align,
        uint EntSize);

    internal readonly record struct SymbolDef(string Name, uint Value, byte Binding, ushort SectionIndex);
}
