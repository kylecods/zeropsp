using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace ZeroPsp.Tools
{
    /// <summary>
    /// Converts a linked 32-bit little-endian MIPS ELF binary into a Sony PSP relocatable PRX (<c>ET_PSP_PRX</c>) executable.
    /// </summary>
    /// <remarks>
    /// Validates the ELF header, program headers, and <c>.rodata.sceModuleInfo</c> section, converts <c>SHT_REL</c> MIPS relocations
    /// for <c>SHF_ALLOC</c> sections into <c>SHT_PRXRELOC</c> (<c>0x700000A0</c>), emits a <c>PT_PRXRELOC</c> (<c>0x700000A0</c>) program header,
    /// updates <c>e_type</c> to <c>0xFFA0</c>, and sets the first <c>PT_LOAD</c> segment's <c>p_paddr</c> to the file offset of <c>.rodata.sceModuleInfo</c>
    /// (with bit 31 set for kernel-mode modules).
    /// </remarks>
    public static class PrxGenerator
    {
        #region Fields

        /// <summary>
        /// MIPS ELF machine identifier (<c>EM_MIPS = 8</c>).
        /// </summary>
        public const ushort EmMips = 8;

        /// <summary>
        /// Sony PSP PRX ELF type (<c>ET_PSP_PRX = 0xFFA0</c>).
        /// </summary>
        public const ushort EtPspPrx = 0xFFA0;

        /// <summary>
        /// Sony PSP PRX relocation program header type (<c>PT_PRXRELOC = 0x700000A0</c>).
        /// </summary>
        public const uint PtPrxReloc = 0x700000A0u;

        /// <summary>
        /// Sony PSP PRX relocation section type (<c>SHT_PRXRELOC = 0x700000A0</c>).
        /// </summary>
        public const uint ShtPrxReloc = 0x700000A0u;

        private const byte ElfClass32 = 1;
        private const byte ElfDataLsb = 1;
        private const int ElfHeaderSize = 52;
        private const uint ElfMagic = 0x464C457Fu;
        private const ushort EtExec = 2;
        private const ushort EtRel = 1;
        private const ushort KernelModuleAttribute = 0x1000;
        private const int MaxLoadSegments = 255;
        private const int ModuleInfoMinSize = 52;
        private const string ModuleInfoSectionName = ".rodata.sceModuleInfo";
        private const uint PfRead = 4u;
        private const int ProgramHeaderSize = 32;
        private const uint PtLoad = 1u;
        private const uint RelMips16 = 1u;
        private const uint RelMips26 = 4u;
        private const uint RelMips32 = 2u;
        private const uint RelMipsGprel16 = 7u;
        private const uint RelMipsHi16 = 5u;
        private const uint RelMipsLo16 = 6u;
        private const uint RelMipsNone = 0u;
        private const int RelocationEntrySize = 8;
        private const int SectionHeaderSize = 40;
        private const uint ShfAlloc = 0x2u;
        private const ushort ShnAbs = 0xFFF1;
        private const ushort ShnUndef = 0;
        private const uint ShtNoBits = 8u;
        private const uint ShtRel = 9u;
        private const uint ShtRela = 4u;
        private const uint ShtSymTab = 2u;
        private const byte StbWeak = 2;
        private const int SymbolEntrySize = 16;

        #endregion

        #region Public Methods

        /// <summary>
        /// Converts a 32-bit little-endian MIPS ELF image into a PSP PRX binary.
        /// </summary>
        /// <param name="elfBytes">The input ELF32 MIPS binary bytes.</param>
        /// <returns>
        /// The converted PSP PRX binary bytes.
        /// </returns>
        /// <example>
        /// <code>
        /// byte[] elf = File.ReadAllBytes("app.elf");
        /// byte[] prx = PrxGenerator.Convert(elf);
        /// </code>
        /// </example>
        /// <remarks>
        /// Throws <see cref="InvalidDataException"/> if the ELF headers, section bounds, relocation types, or <c>.rodata.sceModuleInfo</c> structure are invalid.
        /// </remarks>
        public static byte[] Convert(ReadOnlySpan<byte> elfBytes)
        {
            if (elfBytes.Length < ElfHeaderSize)
            {
                throw new InvalidDataException($"ELF image is too small ({elfBytes.Length} bytes; minimum {ElfHeaderSize} bytes).");
            }

            uint magic = BinaryPrimitives.ReadUInt32LittleEndian(elfBytes[0..4]);

            if (magic != ElfMagic)
            {
                throw new InvalidDataException($"Invalid ELF magic: 0x{magic:X8} (expected 0x{ElfMagic:X8}).");
            }

            byte elfClass = elfBytes[4];

            if (elfClass != ElfClass32)
            {
                throw new InvalidDataException($"Unsupported ELF class {elfClass}; only 32-bit ELF (ELFCLASS32 = 1) is supported.");
            }

            byte elfData = elfBytes[5];

            if (elfData != ElfDataLsb)
            {
                throw new InvalidDataException($"Unsupported ELF byte order {elfData}; only little-endian ELF (ELFDATA2LSB = 1) is supported.");
            }

            ushort eType = BinaryPrimitives.ReadUInt16LittleEndian(elfBytes[16..18]);

            if (eType != EtExec && eType != EtRel)
            {
                throw new InvalidDataException($"Unsupported ELF type 0x{eType:X4}; expected ET_EXEC (2) or ET_REL (1).");
            }

            ushort eMachine = BinaryPrimitives.ReadUInt16LittleEndian(elfBytes[18..20]);

            if (eMachine != EmMips)
            {
                throw new InvalidDataException($"Unsupported ELF machine {eMachine}; expected EM_MIPS (8).");
            }

            uint ePhoff = BinaryPrimitives.ReadUInt32LittleEndian(elfBytes[28..32]);
            uint eShoff = BinaryPrimitives.ReadUInt32LittleEndian(elfBytes[32..36]);
            ushort eEhsize = BinaryPrimitives.ReadUInt16LittleEndian(elfBytes[40..42]);
            ushort ePhentsize = BinaryPrimitives.ReadUInt16LittleEndian(elfBytes[42..44]);
            ushort ePhnum = BinaryPrimitives.ReadUInt16LittleEndian(elfBytes[44..46]);
            ushort eShentsize = BinaryPrimitives.ReadUInt16LittleEndian(elfBytes[46..48]);
            ushort eShnum = BinaryPrimitives.ReadUInt16LittleEndian(elfBytes[48..50]);
            ushort eShstrndx = BinaryPrimitives.ReadUInt16LittleEndian(elfBytes[50..52]);

            if (eEhsize < ElfHeaderSize)
            {
                throw new InvalidDataException($"Invalid ELF header size {eEhsize}; expected at least {ElfHeaderSize}.");
            }

            if (eShoff == 0u || eShnum == 0 || eShentsize != SectionHeaderSize)
            {
                throw new InvalidDataException("ELF file is missing a valid section header table.");
            }

            ulong shTableEnd = (ulong)eShoff + ((ulong)eShnum * SectionHeaderSize);

            if (shTableEnd > (ulong)elfBytes.Length)
            {
                throw new InvalidDataException($"ELF section header table [{eShoff}..{shTableEnd}) exceeds file length ({elfBytes.Length}).");
            }

            if (eShstrndx >= eShnum)
            {
                throw new InvalidDataException($"ELF e_shstrndx ({eShstrndx}) is out of range (section count {eShnum}).");
            }

            List<ProgramHeaderInfo> allProgramHeaders = ParseProgramHeaders(elfBytes, ePhoff, ePhentsize, ePhnum, out List<ProgramHeaderInfo> loadSegments);

            if (loadSegments.Count == 0)
            {
                throw new InvalidDataException("ELF binary contains no PT_LOAD program headers; at least one PT_LOAD segment is required for PSP PRX.");
            }

            if (loadSegments.Count > MaxLoadSegments)
            {
                throw new InvalidDataException($"ELF binary contains {loadSegments.Count} PT_LOAD segments, exceeding the PSP PRX limit of {MaxLoadSegments}.");
            }

            SectionHeaderInfo[] sections = ParseSections(elfBytes, eShoff, eShnum);
            SectionHeaderInfo shstrtab = sections[eShstrndx];
            SectionHeaderInfo? moduleInfoSection = null;
            SectionHeaderInfo? symtabSection = null;

            for (int i = 0; i < sections.Length; i++)
            {
                string name = ReadNullTerminatedString(elfBytes, shstrtab, sections[i].NameOffset);
                sections[i] = sections[i] with { Name = name };

                if (string.Equals(name, ModuleInfoSectionName, StringComparison.Ordinal))
                {
                    moduleInfoSection = sections[i];
                }

                if (sections[i].Type == ShtSymTab)
                {
                    symtabSection = sections[i];
                }
            }

            if (moduleInfoSection is null)
            {
                throw new InvalidDataException($"ELF binary is missing required '{ModuleInfoSectionName}' section.");
            }

            ushort moduleAttributes = ValidateModuleInfo(elfBytes, moduleInfoSection.Value);

            SymbolInfo[]? symbols = symtabSection is not null
                ? ParseSymbols(elfBytes, sections, symtabSection.Value)
                : null;

            byte[] workBuffer = elfBytes.ToArray();
            List<ConvertedRelocSection> convertedSections = [];

            for (int i = 0; i < sections.Length; i++)
            {
                SectionHeaderInfo relSection = sections[i];

                if (relSection.Type == ShtRela)
                {
                    if (relSection.Info >= (uint)sections.Length)
                    {
                        throw new InvalidDataException($"Relocation section '{relSection.Name}' references out-of-range target section {relSection.Info}.");
                    }

                    if ((sections[relSection.Info].Flags & ShfAlloc) != 0u)
                    {
                        throw new InvalidDataException($"ELF relocation section '{relSection.Name}' uses SHT_RELA, which is not supported for PSP PRX; link with SHT_REL.");
                    }

                    continue;
                }

                if (relSection.Type != ShtRel)
                {
                    continue;
                }

                uint convertedSize = ConvertRelocationSection(
                    workBuffer,
                    eType,
                    ref sections[i],
                    sections,
                    loadSegments,
                    symbols,
                    out bool targetsAlloc);

                if (targetsAlloc)
                {
                    convertedSections.Add(new ConvertedRelocSection(i, sections[i].FileOffset, convertedSize));
                }
            }

            return BuildFinalPrxImage(
                workBuffer,
                ePhoff,
                eShoff,
                allProgramHeaders,
                loadSegments,
                sections,
                convertedSections,
                moduleInfoSection.Value.FileOffset,
                moduleAttributes);
        }

        /// <summary>
        /// Reads a MIPS ELF file from disk, converts it to PSP PRX format, and writes the output file.
        /// </summary>
        /// <param name="inputElfPath">The source ELF file path.</param>
        /// <param name="outputPrxPath">The destination PRX file path.</param>
        /// <remarks>
        /// Creates output parent directories if they do not already exist.
        /// </remarks>
        public static void ConvertFile(string inputElfPath, string outputPrxPath)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(inputElfPath);
            ArgumentException.ThrowIfNullOrWhiteSpace(outputPrxPath);

            byte[] elfBytes = File.ReadAllBytes(inputElfPath);
            byte[] prxBytes = Convert(elfBytes);

            string? directory = Path.GetDirectoryName(outputPrxPath);

            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllBytes(outputPrxPath, prxBytes);
        }

        #endregion

        #region Private Methods

        private static uint Align4(uint value)
        {
            uint remainder = value & 3u;
            uint aligned = remainder == 0u ? value : checked(value + (4u - remainder));

            return aligned;
        }

        private static byte[] BuildFinalPrxImage(
            byte[] workBuffer,
            uint originalPhoff,
            uint originalShoff,
            List<ProgramHeaderInfo> allProgramHeaders,
            List<ProgramHeaderInfo> loadSegments,
            SectionHeaderInfo[] sections,
            List<ConvertedRelocSection> convertedSections,
            uint moduleInfoOffset,
            ushort moduleAttributes)
        {
            List<ConvertedRelocSection> nonEmptyRelocs = [];
            uint totalRelocSize = 0u;

            for (int i = 0; i < convertedSections.Count; i++)
            {
                if (convertedSections[i].Size > 0u)
                {
                    nonEmptyRelocs.Add(convertedSections[i]);
                    totalRelocSize = checked(totalRelocSize + convertedSections[i].Size);
                }
            }

            bool relocsContiguous = IsContiguousRelocRange(nonEmptyRelocs);
            uint relocTableOffset = 0u;
            byte[]? mergedRelocBytes = null;

            if (nonEmptyRelocs.Count > 0)
            {
                if (relocsContiguous)
                {
                    relocTableOffset = nonEmptyRelocs[0].FileOffset;
                }
                else
                {
                    mergedRelocBytes = new byte[totalRelocSize];
                    uint writeCursor = 0u;

                    for (int i = 0; i < nonEmptyRelocs.Count; i++)
                    {
                        ConvertedRelocSection item = nonEmptyRelocs[i];
                        workBuffer.AsSpan((int)item.FileOffset, (int)item.Size).CopyTo(mergedRelocBytes.AsSpan((int)writeCursor));
                        writeCursor += item.Size;
                    }
                }
            }

            uint oldPhEnd = originalPhoff + ((uint)allProgramHeaders.Count * ProgramHeaderSize);
            uint newPhEnd = oldPhEnd + ProgramHeaderSize;

            bool loadOverlapsInsertion = false;

            for (int i = 0; i < loadSegments.Count; i++)
            {
                ProgramHeaderInfo seg = loadSegments[i];

                if (oldPhEnd > seg.FileOffset && originalPhoff < seg.FileOffset + seg.FileSize)
                {
                    loadOverlapsInsertion = true;
                    break;
                }
            }

            bool fitsInPlace = !loadOverlapsInsertion && CanInsertProgramHeaderInPlace(originalPhoff, oldPhEnd, newPhEnd, originalShoff, sections, workBuffer.Length);

            byte[] result;
            uint finalPhoff;
            uint finalShoff;

            if (fitsInPlace)
            {
                result = workBuffer;
                finalPhoff = originalPhoff;
                finalShoff = originalShoff;
            }
            else if (!loadOverlapsInsertion)
            {
                int insertAt = (int)oldPhEnd;
                result = new byte[workBuffer.Length + ProgramHeaderSize];
                workBuffer.AsSpan(0, insertAt).CopyTo(result.AsSpan(0, insertAt));
                workBuffer.AsSpan(insertAt).CopyTo(result.AsSpan(insertAt + ProgramHeaderSize));

                finalPhoff = originalPhoff;
                finalShoff = originalShoff >= oldPhEnd ? originalShoff + ProgramHeaderSize : originalShoff;

                if (moduleInfoOffset >= oldPhEnd)
                {
                    moduleInfoOffset += ProgramHeaderSize;
                }

                if (relocsContiguous && nonEmptyRelocs.Count > 0 && relocTableOffset >= oldPhEnd)
                {
                    relocTableOffset += ProgramHeaderSize;
                }

                for (int i = 0; i < allProgramHeaders.Count; i++)
                {
                    ProgramHeaderInfo ph = allProgramHeaders[i];

                    if (ph.FileOffset >= oldPhEnd)
                    {
                        allProgramHeaders[i] = ph with { FileOffset = ph.FileOffset + ProgramHeaderSize };
                    }
                }

                for (int i = 0; i < sections.Length; i++)
                {
                    SectionHeaderInfo sec = sections[i];

                    if (sec.Type != ShtNoBits && sec.FileOffset >= oldPhEnd)
                    {
                        sections[i] = sec with { FileOffset = sec.FileOffset + ProgramHeaderSize };
                    }
                }
            }
            else
            {
                uint shTableBytes = (uint)(sections.Length * SectionHeaderSize);
                uint appendedPhOffset = Align4((uint)workBuffer.Length);
                uint newPhTableSize = (uint)((allProgramHeaders.Count + 1) * ProgramHeaderSize);
                uint appendedShOffset = Align4(appendedPhOffset + newPhTableSize);

                result = new byte[checked((int)(appendedShOffset + shTableBytes))];
                workBuffer.CopyTo(result.AsSpan());

                finalPhoff = appendedPhOffset;
                finalShoff = appendedShOffset;
            }

            if (mergedRelocBytes is not null)
            {
                uint shTableBytes = (uint)(sections.Length * SectionHeaderSize);
                uint relocDest = Align4(finalShoff);
                uint newShOffset = Align4(relocDest + totalRelocSize);

                byte[] expanded = new byte[checked((int)(newShOffset + shTableBytes))];
                int copyLen = Math.Min(result.Length, (int)relocDest);
                result.AsSpan(0, copyLen).CopyTo(expanded.AsSpan());

                mergedRelocBytes.CopyTo(expanded.AsSpan((int)relocDest));
                relocTableOffset = relocDest;

                uint cursor = relocDest;

                for (int i = 0; i < nonEmptyRelocs.Count; i++)
                {
                    int secIndex = nonEmptyRelocs[i].SectionIndex;
                    sections[secIndex] = sections[secIndex] with { FileOffset = cursor };
                    cursor += nonEmptyRelocs[i].Size;
                }

                result = expanded;
                finalShoff = newShOffset;
            }

            int firstLoadIndex = -1;

            for (int i = 0; i < allProgramHeaders.Count; i++)
            {
                if (allProgramHeaders[i].Type == PtLoad)
                {
                    firstLoadIndex = i;
                    break;
                }
            }

            uint encodedModuleInfoPaddr = (moduleAttributes & KernelModuleAttribute) != 0
                ? (0x80000000u | moduleInfoOffset)
                : moduleInfoOffset;

            allProgramHeaders[firstLoadIndex] = allProgramHeaders[firstLoadIndex] with { PhysicalAddress = encodedModuleInfoPaddr };

            allProgramHeaders.Add(new ProgramHeaderInfo(
                HeaderFileOffset: 0,
                Type: PtPrxReloc,
                FileOffset: relocTableOffset,
                VirtualAddress: 0u,
                PhysicalAddress: 0u,
                FileSize: totalRelocSize,
                MemorySize: 0u,
                Flags: PfRead,
                Align: 4u));

            Span<byte> outSpan = result;

            BinaryPrimitives.WriteUInt16LittleEndian(outSpan[16..18], EtPspPrx);
            BinaryPrimitives.WriteUInt32LittleEndian(outSpan[28..32], finalPhoff);
            BinaryPrimitives.WriteUInt32LittleEndian(outSpan[32..36], finalShoff);
            BinaryPrimitives.WriteUInt16LittleEndian(outSpan[44..46], (ushort)allProgramHeaders.Count);

            for (int i = 0; i < allProgramHeaders.Count; i++)
            {
                int phOffset = checked((int)finalPhoff + (i * ProgramHeaderSize));
                ProgramHeaderInfo ph = allProgramHeaders[i];

                BinaryPrimitives.WriteUInt32LittleEndian(outSpan.Slice(phOffset, 4), ph.Type);
                BinaryPrimitives.WriteUInt32LittleEndian(outSpan.Slice(phOffset + 4, 4), ph.FileOffset);
                BinaryPrimitives.WriteUInt32LittleEndian(outSpan.Slice(phOffset + 8, 4), ph.VirtualAddress);
                BinaryPrimitives.WriteUInt32LittleEndian(outSpan.Slice(phOffset + 12, 4), ph.PhysicalAddress);
                BinaryPrimitives.WriteUInt32LittleEndian(outSpan.Slice(phOffset + 16, 4), ph.FileSize);
                BinaryPrimitives.WriteUInt32LittleEndian(outSpan.Slice(phOffset + 20, 4), ph.MemorySize);
                BinaryPrimitives.WriteUInt32LittleEndian(outSpan.Slice(phOffset + 24, 4), ph.Flags);
                BinaryPrimitives.WriteUInt32LittleEndian(outSpan.Slice(phOffset + 28, 4), ph.Align);
            }

            for (int i = 0; i < sections.Length; i++)
            {
                int shOffset = checked((int)finalShoff + (i * SectionHeaderSize));
                SectionHeaderInfo sec = sections[i];

                BinaryPrimitives.WriteUInt32LittleEndian(outSpan.Slice(shOffset, 4), sec.NameOffset);
                BinaryPrimitives.WriteUInt32LittleEndian(outSpan.Slice(shOffset + 4, 4), sec.Type);
                BinaryPrimitives.WriteUInt32LittleEndian(outSpan.Slice(shOffset + 8, 4), sec.Flags);
                BinaryPrimitives.WriteUInt32LittleEndian(outSpan.Slice(shOffset + 12, 4), sec.VirtualAddress);
                BinaryPrimitives.WriteUInt32LittleEndian(outSpan.Slice(shOffset + 16, 4), sec.FileOffset);
                BinaryPrimitives.WriteUInt32LittleEndian(outSpan.Slice(shOffset + 20, 4), sec.Size);
                BinaryPrimitives.WriteUInt32LittleEndian(outSpan.Slice(shOffset + 24, 4), sec.Link);
                BinaryPrimitives.WriteUInt32LittleEndian(outSpan.Slice(shOffset + 28, 4), sec.Info);
                BinaryPrimitives.WriteUInt32LittleEndian(outSpan.Slice(shOffset + 32, 4), sec.Align);
                BinaryPrimitives.WriteUInt32LittleEndian(outSpan.Slice(shOffset + 36, 4), sec.EntrySize);
            }

            return result;
        }

        private static bool CanInsertProgramHeaderInPlace(
            uint ePhoff,
            uint oldPhEnd,
            uint newPhEnd,
            uint eShoff,
            SectionHeaderInfo[] sections,
            int fileLength)
        {
            if ((ulong)newPhEnd > (ulong)fileLength)
            {
                return false;
            }

            ulong shTableEnd = (ulong)eShoff + ((ulong)sections.Length * SectionHeaderSize);

            if (eShoff < newPhEnd && shTableEnd > oldPhEnd)
            {
                return false;
            }

            for (int i = 0; i < sections.Length; i++)
            {
                SectionHeaderInfo sec = sections[i];

                if (sec.Type == ShtNoBits || sec.Size == 0u)
                {
                    continue;
                }

                ulong secEnd = (ulong)sec.FileOffset + sec.Size;

                if (sec.FileOffset < newPhEnd && secEnd > oldPhEnd)
                {
                    return false;
                }
            }

            return newPhEnd >= ePhoff;
        }

        private static uint ConvertRelocationSection(
            Span<byte> output,
            ushort elfType,
            ref SectionHeaderInfo relSection,
            SectionHeaderInfo[] sections,
            List<ProgramHeaderInfo> loadSegments,
            SymbolInfo[]? symbols,
            out bool targetsAlloc)
        {
            if (relSection.Info >= (uint)sections.Length)
            {
                throw new InvalidDataException($"Relocation section '{relSection.Name}' references out-of-range target section {relSection.Info}.");
            }

            SectionHeaderInfo targetSection = sections[relSection.Info];

            if ((targetSection.Flags & ShfAlloc) == 0u)
            {
                targetsAlloc = false;

                return relSection.Size;
            }

            targetsAlloc = true;
            uint entrySize = relSection.EntrySize == 0u ? RelocationEntrySize : relSection.EntrySize;

            if (entrySize != RelocationEntrySize || (relSection.Size % RelocationEntrySize) != 0u)
            {
                throw new InvalidDataException($"Relocation section '{relSection.Name}' has invalid entry size ({entrySize}) or unaligned section size ({relSection.Size}).");
            }

            int relCount = (int)(relSection.Size / RelocationEntrySize);
            int baseOffset = (int)relSection.FileOffset;
            int writeIndex = 0;

            for (int j = 0; j < relCount; j++)
            {
                int entryOffset = baseOffset + (j * RelocationEntrySize);
                uint rawOffset = BinaryPrimitives.ReadUInt32LittleEndian(output.Slice(entryOffset, 4));
                uint rawInfo = BinaryPrimitives.ReadUInt32LittleEndian(output.Slice(entryOffset + 4, 4));

                uint relType = rawInfo & 0xFFu;
                uint symIndex = rawInfo >> 8;

                if (relType == RelMipsNone || relType == RelMipsGprel16)
                {
                    continue;
                }

                if (!IsSupportedMipsRelocation(relType))
                {
                    throw new InvalidDataException($"Unsupported MIPS relocation type {relType} in section '{relSection.Name}' at index {j}.");
                }

                if (!TryResolveAddrBase(relSection.Name, symIndex, symbols, loadSegments, targetSection, out uint addrBase))
                {
                    continue;
                }

                uint vaddr = elfType == EtRel
                    ? unchecked(targetSection.VirtualAddress + rawOffset)
                    : rawOffset;

                if (!TryFindLoadSegmentIndex(vaddr, loadSegments, inclusiveEnd: false, out uint ofsBase))
                {
                    throw new InvalidDataException($"Relocation offset 0x{vaddr:X8} in '{relSection.Name}' does not fall within any PT_LOAD segment.");
                }

                uint prxOffset = vaddr - loadSegments[(int)ofsBase].VirtualAddress;
                uint prxInfo = (relType & 0xFFu) | ((ofsBase & 0xFFu) << 8) | ((addrBase & 0xFFu) << 16);

                int destOffset = baseOffset + (writeIndex * RelocationEntrySize);
                BinaryPrimitives.WriteUInt32LittleEndian(output.Slice(destOffset, 4), prxOffset);
                BinaryPrimitives.WriteUInt32LittleEndian(output.Slice(destOffset + 4, 4), prxInfo);
                writeIndex++;
            }

            uint convertedSize = (uint)(writeIndex * RelocationEntrySize);

            if (convertedSize < relSection.Size)
            {
                output.Slice(baseOffset + (int)convertedSize, (int)(relSection.Size - convertedSize)).Clear();
            }

            relSection = relSection with
            {
                Type = ShtPrxReloc,
                Size = convertedSize,
                Link = 0u
            };

            return convertedSize;
        }

        private static bool IsContiguousRelocRange(List<ConvertedRelocSection> nonEmptyRelocs)
        {
            if (nonEmptyRelocs.Count <= 1)
            {
                return true;
            }

            for (int i = 1; i < nonEmptyRelocs.Count; i++)
            {
                uint previousEnd = nonEmptyRelocs[i - 1].FileOffset + nonEmptyRelocs[i - 1].Size;

                if (nonEmptyRelocs[i].FileOffset != previousEnd)
                {
                    return false;
                }
            }

            return true;
        }

        private static bool IsSupportedMipsRelocation(uint relType)
        {
            return relType is RelMips16 or RelMips32 or RelMips26 or RelMipsHi16 or RelMipsLo16;
        }

        private static List<ProgramHeaderInfo> ParseProgramHeaders(
            ReadOnlySpan<byte> elfBytes,
            uint ePhoff,
            ushort ePhentsize,
            ushort ePhnum,
            out List<ProgramHeaderInfo> loadSegments)
        {
            List<ProgramHeaderInfo> allHeaders = [];
            loadSegments = [];

            if (ePhnum == 0)
            {
                return allHeaders;
            }

            if (ePhoff < ElfHeaderSize)
            {
                throw new InvalidDataException($"ELF e_phoff ({ePhoff}) overlaps the ELF header (minimum {ElfHeaderSize}).");
            }

            if (ePhentsize != ProgramHeaderSize)
            {
                throw new InvalidDataException($"Unsupported ELF program header entry size {ePhentsize}; expected {ProgramHeaderSize}.");
            }

            ulong phTableEnd = (ulong)ePhoff + ((ulong)ePhnum * ProgramHeaderSize);

            if (phTableEnd > (ulong)elfBytes.Length)
            {
                throw new InvalidDataException($"ELF program header table [{ePhoff}..{phTableEnd}) exceeds file length ({elfBytes.Length}).");
            }

            for (int i = 0; i < ePhnum; i++)
            {
                int offset = checked((int)ePhoff + (i * ProgramHeaderSize));
                uint pType = BinaryPrimitives.ReadUInt32LittleEndian(elfBytes.Slice(offset, 4));
                uint pOffset = BinaryPrimitives.ReadUInt32LittleEndian(elfBytes.Slice(offset + 4, 4));
                uint pVaddr = BinaryPrimitives.ReadUInt32LittleEndian(elfBytes.Slice(offset + 8, 4));
                uint pPaddr = BinaryPrimitives.ReadUInt32LittleEndian(elfBytes.Slice(offset + 12, 4));
                uint pFilesz = BinaryPrimitives.ReadUInt32LittleEndian(elfBytes.Slice(offset + 16, 4));
                uint pMemsz = BinaryPrimitives.ReadUInt32LittleEndian(elfBytes.Slice(offset + 20, 4));
                uint pFlags = BinaryPrimitives.ReadUInt32LittleEndian(elfBytes.Slice(offset + 24, 4));
                uint pAlign = BinaryPrimitives.ReadUInt32LittleEndian(elfBytes.Slice(offset + 28, 4));

                if ((ulong)pOffset + pFilesz > (ulong)elfBytes.Length)
                {
                    throw new InvalidDataException($"ELF program header {i} file range [{pOffset}..{(ulong)pOffset + pFilesz}) exceeds file length ({elfBytes.Length}).");
                }

                ProgramHeaderInfo info = new(offset, pType, pOffset, pVaddr, pPaddr, pFilesz, pMemsz, pFlags, pAlign);
                allHeaders.Add(info);

                if (pType == PtLoad)
                {
                    loadSegments.Add(info);
                }
            }

            return allHeaders;
        }

        private static SectionHeaderInfo[] ParseSections(ReadOnlySpan<byte> elfBytes, uint eShoff, ushort eShnum)
        {
            SectionHeaderInfo[] sections = new SectionHeaderInfo[eShnum];

            for (int i = 0; i < eShnum; i++)
            {
                int offset = checked((int)eShoff + (i * SectionHeaderSize));
                uint shName = BinaryPrimitives.ReadUInt32LittleEndian(elfBytes.Slice(offset, 4));
                uint shType = BinaryPrimitives.ReadUInt32LittleEndian(elfBytes.Slice(offset + 4, 4));
                uint shFlags = BinaryPrimitives.ReadUInt32LittleEndian(elfBytes.Slice(offset + 8, 4));
                uint shAddr = BinaryPrimitives.ReadUInt32LittleEndian(elfBytes.Slice(offset + 12, 4));
                uint shOffset = BinaryPrimitives.ReadUInt32LittleEndian(elfBytes.Slice(offset + 16, 4));
                uint shSize = BinaryPrimitives.ReadUInt32LittleEndian(elfBytes.Slice(offset + 20, 4));
                uint shLink = BinaryPrimitives.ReadUInt32LittleEndian(elfBytes.Slice(offset + 24, 4));
                uint shInfo = BinaryPrimitives.ReadUInt32LittleEndian(elfBytes.Slice(offset + 28, 4));
                uint shAlign = BinaryPrimitives.ReadUInt32LittleEndian(elfBytes.Slice(offset + 32, 4));
                uint shEntsize = BinaryPrimitives.ReadUInt32LittleEndian(elfBytes.Slice(offset + 36, 4));

                if (shType != ShtNoBits && ((ulong)shOffset + shSize > (ulong)elfBytes.Length))
                {
                    throw new InvalidDataException($"ELF section {i} data range [{shOffset}..{(ulong)shOffset + shSize}) exceeds file length ({elfBytes.Length}).");
                }

                sections[i] = new SectionHeaderInfo(
                    offset,
                    shName,
                    shType,
                    shFlags,
                    shAddr,
                    shOffset,
                    shSize,
                    shLink,
                    shInfo,
                    shAlign,
                    shEntsize,
                    string.Empty);
            }

            return sections;
        }

        private static SymbolInfo[] ParseSymbols(
            ReadOnlySpan<byte> elfBytes,
            SectionHeaderInfo[] sections,
            SectionHeaderInfo symtabSection)
        {
            uint entrySize = symtabSection.EntrySize == 0u ? SymbolEntrySize : symtabSection.EntrySize;

            if (entrySize != SymbolEntrySize || (symtabSection.Size % SymbolEntrySize) != 0u)
            {
                throw new InvalidDataException($"ELF symbol table has invalid entry size ({entrySize}) or unaligned size ({symtabSection.Size}).");
            }

            if (symtabSection.Link >= (uint)sections.Length)
            {
                throw new InvalidDataException($"ELF symbol table sh_link ({symtabSection.Link}) is out of range.");
            }

            SectionHeaderInfo strtab = sections[symtabSection.Link];
            int count = (int)(symtabSection.Size / SymbolEntrySize);
            SymbolInfo[] symbols = new SymbolInfo[count];

            for (int i = 0; i < count; i++)
            {
                int offset = checked((int)symtabSection.FileOffset + (i * SymbolEntrySize));
                uint stName = BinaryPrimitives.ReadUInt32LittleEndian(elfBytes.Slice(offset, 4));
                uint stValue = BinaryPrimitives.ReadUInt32LittleEndian(elfBytes.Slice(offset + 4, 4));
                byte stInfo = elfBytes[offset + 12];
                ushort stShndx = BinaryPrimitives.ReadUInt16LittleEndian(elfBytes.Slice(offset + 14, 2));
                string name = ReadNullTerminatedString(elfBytes, strtab, stName);

                symbols[i] = new SymbolInfo(name, stValue, (byte)(stInfo >> 4), stShndx);
            }

            return symbols;
        }

        private static string ReadNullTerminatedString(ReadOnlySpan<byte> elfBytes, SectionHeaderInfo stringTable, uint offset)
        {
            if (stringTable.Type == ShtNoBits || offset >= stringTable.Size)
            {
                return string.Empty;
            }

            int start = checked((int)stringTable.FileOffset + (int)offset);
            int maxLen = checked((int)(stringTable.Size - offset));
            ReadOnlySpan<byte> slice = elfBytes.Slice(start, maxLen);
            int nullIdx = slice.IndexOf((byte)0);
            ReadOnlySpan<byte> strBytes = nullIdx >= 0 ? slice[..nullIdx] : slice;

            return Encoding.UTF8.GetString(strBytes);
        }

        private static bool TryFindLoadSegmentIndex(
            uint vaddr,
            List<ProgramHeaderInfo> loadSegments,
            bool inclusiveEnd,
            out uint segmentIndex)
        {
            for (int i = 0; i < loadSegments.Count; i++)
            {
                ProgramHeaderInfo segment = loadSegments[i];
                ulong start = segment.VirtualAddress;
                ulong end = start + segment.MemorySize;

                bool inRange = inclusiveEnd
                    ? (vaddr >= start && vaddr <= end)
                    : (vaddr >= start && vaddr < end);

                if (inRange)
                {
                    segmentIndex = (uint)i;

                    return true;
                }
            }

            segmentIndex = 0u;

            return false;
        }

        private static bool TryResolveAddrBase(
            string relSectionName,
            uint symIndex,
            SymbolInfo[]? symbols,
            List<ProgramHeaderInfo> loadSegments,
            SectionHeaderInfo targetSection,
            out uint addrBase)
        {
            if (symbols is null)
            {
                addrBase = 0u;

                return true;
            }

            if (symIndex >= (uint)symbols.Length)
            {
                throw new InvalidDataException($"Relocation references out-of-range symbol index {symIndex} (symbol count {symbols.Length}).");
            }

            SymbolInfo symbol = symbols[symIndex];

            if (symbol.SectionIndex == ShnUndef)
            {
                if (symbol.Binding == StbWeak)
                {
                    addrBase = 0u;

                    return false;
                }

                throw new InvalidDataException($"Relocation in '{relSectionName}' references undefined strong symbol '{symbol.Name}' (index {symIndex}).");
            }

            if (TryFindLoadSegmentIndex(symbol.Value, loadSegments, inclusiveEnd: true, out addrBase))
            {
                return true;
            }

            if (symbol.SectionIndex == ShnAbs)
            {
                if (string.Equals(symbol.Name, "_gp", StringComparison.Ordinal) ||
                    string.Equals(targetSection.Name, ModuleInfoSectionName, StringComparison.Ordinal))
                {
                    addrBase = 0u;

                    return true;
                }

                addrBase = 0u;

                return false;
            }

            addrBase = 0u;

            return true;
        }

        private static ushort ValidateModuleInfo(ReadOnlySpan<byte> elfBytes, SectionHeaderInfo moduleInfoSection)
        {
            if (moduleInfoSection.Type == ShtNoBits)
            {
                throw new InvalidDataException($"Section '{ModuleInfoSectionName}' cannot be SHT_NOBITS.");
            }

            if (moduleInfoSection.Size < ModuleInfoMinSize)
            {
                throw new InvalidDataException($"Section '{ModuleInfoSectionName}' is too small ({moduleInfoSection.Size} bytes; minimum {ModuleInfoMinSize} bytes).");
            }

            ReadOnlySpan<byte> info = elfBytes.Slice((int)moduleInfoSection.FileOffset, ModuleInfoMinSize);
            ushort modAttribute = BinaryPrimitives.ReadUInt16LittleEndian(info.Slice(0, 2));
            ReadOnlySpan<byte> moduleNameBytes = info.Slice(4, 28);
            int nullIdx = moduleNameBytes.IndexOf((byte)0);

            if (nullIdx <= 0)
            {
                throw new InvalidDataException($"Section '{ModuleInfoSectionName}' contains an empty or unterminated module name.");
            }

            uint entTop = BinaryPrimitives.ReadUInt32LittleEndian(info.Slice(36, 4));
            uint entEnd = BinaryPrimitives.ReadUInt32LittleEndian(info.Slice(40, 4));
            uint stubTop = BinaryPrimitives.ReadUInt32LittleEndian(info.Slice(44, 4));
            uint stubEnd = BinaryPrimitives.ReadUInt32LittleEndian(info.Slice(48, 4));

            if (entTop > entEnd)
            {
                throw new InvalidDataException($"Section '{ModuleInfoSectionName}' has invalid export bounds (ent_top 0x{entTop:X8} > ent_end 0x{entEnd:X8}).");
            }

            if (stubTop > stubEnd)
            {
                throw new InvalidDataException($"Section '{ModuleInfoSectionName}' has invalid stub bounds (stub_top 0x{stubTop:X8} > stub_end 0x{stubEnd:X8}).");
            }

            return modAttribute;
        }

        #endregion
    }

    internal readonly record struct ConvertedRelocSection(int SectionIndex, uint FileOffset, uint Size);

    internal readonly record struct ProgramHeaderInfo(
        int HeaderFileOffset,
        uint Type,
        uint FileOffset,
        uint VirtualAddress,
        uint PhysicalAddress,
        uint FileSize,
        uint MemorySize,
        uint Flags,
        uint Align);

    internal readonly record struct SectionHeaderInfo(
        int HeaderFileOffset,
        uint NameOffset,
        uint Type,
        uint Flags,
        uint VirtualAddress,
        uint FileOffset,
        uint Size,
        uint Link,
        uint Info,
        uint Align,
        uint EntrySize,
        string Name);

    internal readonly record struct SymbolInfo(
        string Name,
        uint Value,
        byte Binding,
        ushort SectionIndex);
}
