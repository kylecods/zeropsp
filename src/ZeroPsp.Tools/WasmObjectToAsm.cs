using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace ZeroPsp.Tools
{
    /// <summary>
    /// Converts a WebAssembly relocatable object file emitted by NativeAOT-LLVM (such as <c>App.bc</c> or <c>App.external.o</c>)
    /// into MIPS32 GNU/LLVM assembly (<c>.s</c>) preserving all data segments, alignments, symbol bindings, and 32-bit relocations.
    /// </summary>
    /// <remarks>
    /// Parses standard WebAssembly <c>IMPORT</c>, <c>DATA</c>, <c>linking</c> (v2), and <c>reloc.DATA</c> sections cleanly without external tools.
    /// </remarks>
    public static class WasmObjectToAsm
    {
        #region Fields

        private const byte RelocFunctionIndexI32 = 26;
        private const byte RelocFunctionOffsetI32 = 8;
        private const byte RelocMemoryAddrI32 = 5;
        private const byte RelocMemoryAddrLeb = 3;
        private const byte RelocMemoryAddrLocRelI32 = 23;
        private const byte RelocMemoryAddrRelSleb = 11;
        private const byte RelocMemoryAddrSleb = 4;
        private const byte RelocMemoryAddrTlsSleb = 21;
        private const byte RelocSectionOffsetI32 = 9;
        private const byte RelocTableIndexI32 = 2;
        private const byte SectionCustom = 0;
        private const byte SectionData = 11;
        private const byte SectionImport = 2;
        private const byte SubSectionSegmentInfo = 5;
        private const byte SubSectionSymbolTable = 8;
        private const uint SymBindingLocal = 0x02u;
        private const uint SymBindingWeak = 0x01u;
        private const uint SymExplicitName = 0x40u;
        private const byte SymKindData = 1;
        private const byte SymKindEvent = 4;
        private const byte SymKindFunction = 0;
        private const byte SymKindGlobal = 2;
        private const byte SymKindSection = 3;
        private const byte SymKindTable = 5;
        private const uint SymUndefined = 0x10u;

        #endregion

        #region Public Methods

        /// <summary>
        /// Converts a WebAssembly relocatable object byte buffer into MIPS32 assembly text.
        /// </summary>
        /// <param name="wasmBytes">The raw WebAssembly <c>.o</c> / <c>.bc</c> data object bytes.</param>
        /// <returns>
        /// The generated MIPS32 assembly source containing all data segments, symbols, and relocations.
        /// </returns>
        /// <example>
        /// <code>
        /// byte[] wasmObj = File.ReadAllBytes("HelloPsp.bc");
        /// string asm = WasmObjectToAsm.Convert(wasmObj);
        /// </code>
        /// </example>
        /// <remarks>
        /// Throws <see cref="InvalidDataException"/> if the input is not a valid WebAssembly v1 linking v2 object file.
        /// </remarks>
        public static string Convert(ReadOnlySpan<byte> wasmBytes)
        {
            if (wasmBytes.Length < 8 ||
                wasmBytes[0] != 0x00 ||
                wasmBytes[1] != 0x61 ||
                wasmBytes[2] != 0x73 ||
                wasmBytes[3] != 0x6D ||
                wasmBytes[4] != 0x01 ||
                wasmBytes[5] != 0x00 ||
                wasmBytes[6] != 0x00 ||
                wasmBytes[7] != 0x00)
            {
                throw new InvalidDataException("Input file is not a valid WebAssembly v1 object file.");
            }

            List<string> importedFunctions = [];
            List<WasmDataSegment> dataSegments = [];
            List<WasmSegmentInfo> segmentInfos = [];
            List<WasmSymbol> symbols = [];
            List<WasmRelocation> dataRelocations = [];

            int pos = 8;

            while (pos < wasmBytes.Length)
            {
                byte sectionId = ReadByte(wasmBytes, ref pos);
                uint sectionSize = ReadVarUInt32(wasmBytes, ref pos);

                if (sectionSize > (uint)(wasmBytes.Length - pos))
                {
                    throw new InvalidDataException($"WebAssembly section {sectionId} extends beyond end of file.");
                }

                int sectionEnd = pos + (int)sectionSize;
                ReadOnlySpan<byte> payload = wasmBytes.Slice(pos, (int)sectionSize);

                switch (sectionId)
                {
                    case SectionImport:
                        ParseImportSection(payload, importedFunctions);
                        break;
                    case SectionData:
                        ParseDataSection(payload, dataSegments);
                        break;
                    case SectionCustom:
                        ParseCustomSection(payload, importedFunctions, segmentInfos, symbols, dataRelocations);
                        break;
                }

                pos = sectionEnd;
            }

            return EmitAssembly(dataSegments, segmentInfos, symbols, dataRelocations);
        }

        /// <summary>
        /// Reads a WebAssembly data object file from disk and writes the converted MIPS32 assembly to <paramref name="outputAsmPath"/>.
        /// </summary>
        /// <param name="inputWasmPath">Path to the input WebAssembly object file.</param>
        /// <param name="outputAsmPath">Destination path for the emitted <c>.s</c> file.</param>
        /// <remarks>
        /// Creates parent directories for <paramref name="outputAsmPath"/> if they do not exist.
        /// </remarks>
        public static void ConvertFile(string inputWasmPath, string outputAsmPath)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(inputWasmPath);
            ArgumentException.ThrowIfNullOrWhiteSpace(outputAsmPath);

            byte[] wasmBytes = File.ReadAllBytes(inputWasmPath);
            string assembly = Convert(wasmBytes);

            string? directory = Path.GetDirectoryName(outputAsmPath);

            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(outputAsmPath, assembly, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }

        #endregion

        #region Private Methods

        private static string EmitAssembly(
            List<WasmDataSegment> dataSegments,
            List<WasmSegmentInfo> segmentInfos,
            List<WasmSymbol> symbols,
            List<WasmRelocation> dataRelocations)
        {
            List<WasmSymbol>[] symbolsBySegment = new List<WasmSymbol>[dataSegments.Count];
            List<SegmentRelocation>[] relocsBySegment = new List<SegmentRelocation>[dataSegments.Count];

            for (int i = 0; i < dataSegments.Count; i++)
            {
                symbolsBySegment[i] = [];
                relocsBySegment[i] = [];
            }

            for (int i = 0; i < symbols.Count; i++)
            {
                WasmSymbol sym = symbols[i];

                if (sym.Kind == SymKindData && !sym.IsUndefined && sym.SegmentIndex < (uint)dataSegments.Count)
                {
                    if (sym.Offset > (uint)dataSegments[(int)sym.SegmentIndex].Bytes.Length)
                    {
                        throw new InvalidDataException($"WASM data symbol '{sym.Name}' at offset 0x{sym.Offset:X} lies beyond the end of DATA segment {sym.SegmentIndex}.");
                    }

                    symbolsBySegment[sym.SegmentIndex].Add(sym);
                }
            }

            for (int i = 0; i < dataRelocations.Count; i++)
            {
                WasmRelocation rel = dataRelocations[i];

                if (rel.SymbolIndex >= (uint)symbols.Count)
                {
                    throw new InvalidDataException($"WASM DATA relocation {i} references out-of-range symbol index {rel.SymbolIndex}.");
                }

                int segIdx = FindSegmentForPayloadOffset(dataSegments, rel.PayloadOffset);

                if (segIdx < 0)
                {
                    throw new InvalidDataException($"WASM DATA relocation at payload offset 0x{rel.PayloadOffset:X} does not fall inside any DATA segment.");
                }

                int localOffset = checked((int)(rel.PayloadOffset - dataSegments[segIdx].DataPayloadOffset));
                relocsBySegment[segIdx].Add(new SegmentRelocation(localOffset, rel.RelocType, symbols[(int)rel.SymbolIndex].Name, rel.Addend));
            }

            StringBuilder sb = new();
            sb.Append("    .set noreorder\n");

            for (int i = 0; i < dataSegments.Count; i++)
            {
                WasmDataSegment seg = dataSegments[i];
                string segName = i < segmentInfos.Count && !string.IsNullOrWhiteSpace(segmentInfos[i].Name)
                    ? segmentInfos[i].Name
                    : $".data.wasm_seg_{i}";
                uint alignP2 = i < segmentInfos.Count ? segmentInfos[i].AlignP2 : 2u;
                List<WasmSymbol> segSymbols = symbolsBySegment[i];
                List<SegmentRelocation> segRelocs = relocsBySegment[i];

                if (segRelocs.Count > 0 && alignP2 < 2u)
                {
                    alignP2 = 2u;
                }

                segSymbols.Sort(static (a, b) =>
                {
                    int cmp = a.Offset.CompareTo(b.Offset);

                    return cmp != 0 ? cmp : string.CompareOrdinal(a.Name, b.Name);
                });

                segRelocs.Sort(static (a, b) => a.LocalOffset.CompareTo(b.LocalOffset));

                string sectionFlags = segName.StartsWith(".rodata", StringComparison.Ordinal) ? "a" : "aw";
                byte[] bytes = seg.Bytes;

                // A single @progbits input placed in the linker's .bss output section forces the entire
                // .bss (including the multi-megabyte runtime heap) to be stored in the ELF/PRX file, so
                // zero-filled .bss segments must be emitted as @nobits.
                bool noBits = IsBssSegmentName(segName) && segRelocs.Count == 0 && bytes.AsSpan().IndexOfAnyExcept((byte)0) < 0;

                sb.Append('\n');
                sb.Append("    .section ").Append(FormatAsmSectionName(segName)).Append(",\"").Append(sectionFlags).Append(noBits ? "\",@nobits\n" : "\",@progbits\n");

                if (alignP2 > 0u)
                {
                    sb.Append("    .p2align ").Append(alignP2).Append('\n');
                }

                int symCursor = 0;
                int relCursor = 0;
                int byteCursor = 0;

                while (byteCursor < bytes.Length)
                {
                    while (symCursor < segSymbols.Count && (int)segSymbols[symCursor].Offset == byteCursor)
                    {
                        EmitSymbolHeader(sb, segSymbols[symCursor]);
                        symCursor++;
                    }

                    if (relCursor < segRelocs.Count && segRelocs[relCursor].LocalOffset == byteCursor)
                    {
                        SegmentRelocation rel = segRelocs[relCursor++];
                        EmitRelocationWord(sb, rel);
                        byteCursor += 4;

                        if (symCursor < segSymbols.Count && segSymbols[symCursor].Offset < (uint)byteCursor)
                        {
                            throw new InvalidDataException($"WASM data symbol '{segSymbols[symCursor].Name}' at offset 0x{segSymbols[symCursor].Offset:X} of segment '{segName}' lies inside the relocation word at offset 0x{rel.LocalOffset:X}.");
                        }

                        if (relCursor < segRelocs.Count && segRelocs[relCursor].LocalOffset < byteCursor)
                        {
                            throw new InvalidDataException($"WASM DATA relocation at offset 0x{segRelocs[relCursor].LocalOffset:X} of segment '{segName}' overlaps the relocation word at offset 0x{rel.LocalOffset:X}.");
                        }

                        continue;
                    }

                    int nextBoundary = bytes.Length;

                    if (symCursor < segSymbols.Count && (int)segSymbols[symCursor].Offset < nextBoundary)
                    {
                        nextBoundary = (int)segSymbols[symCursor].Offset;
                    }

                    if (relCursor < segRelocs.Count && segRelocs[relCursor].LocalOffset < nextBoundary)
                    {
                        nextBoundary = segRelocs[relCursor].LocalOffset;
                    }

                    if (noBits)
                    {
                        sb.Append("    .zero ").Append(nextBoundary - byteCursor).Append('\n');
                    }
                    else
                    {
                        EmitByteRun(sb, bytes.AsSpan(byteCursor, nextBoundary - byteCursor));
                    }

                    byteCursor = nextBoundary;
                }

                while (symCursor < segSymbols.Count)
                {
                    EmitSymbolHeader(sb, segSymbols[symCursor]);
                    symCursor++;
                }
            }

            return sb.ToString();
        }

        private static void EmitByteRun(StringBuilder sb, ReadOnlySpan<byte> data)
        {
            int pos = 0;

            while (pos < data.Length)
            {
                if (data[pos] == 0)
                {
                    int zeroStart = pos;

                    while (pos < data.Length && data[pos] == 0)
                    {
                        pos++;
                    }

                    int zeroLen = pos - zeroStart;

                    if (zeroLen >= 4)
                    {
                        sb.Append("    .zero ").Append(zeroLen).Append('\n');

                        continue;
                    }

                    pos = zeroStart;
                }

                int chunk = Math.Min(16, data.Length - pos);
                sb.Append("    .byte ");

                for (int i = 0; i < chunk; i++)
                {
                    if (i > 0)
                    {
                        sb.Append(", ");
                    }

                    sb.Append("0x").Append(data[pos + i].ToString("X2"));
                }

                sb.Append('\n');
                pos += chunk;
            }
        }

        private static void EmitRelocationWord(StringBuilder sb, SegmentRelocation rel)
        {
            string sym = FormatAsmSymbol(rel.SymbolName);

            switch (rel.RelocType)
            {
                case RelocTableIndexI32:
                case RelocFunctionIndexI32:
                    sb.Append("    .word ").Append(sym).Append('\n');
                    break;
                case RelocMemoryAddrI32:
                case RelocFunctionOffsetI32:
                case RelocSectionOffsetI32:
                    if (rel.Addend == 0)
                    {
                        sb.Append("    .word ").Append(sym).Append('\n');
                    }
                    else if (rel.Addend > 0)
                    {
                        sb.Append("    .word ").Append(sym).Append(" + ").Append(rel.Addend).Append('\n');
                    }
                    else
                    {
                        sb.Append("    .word ").Append(sym).Append(" - ").Append(-(long)rel.Addend).Append('\n');
                    }
                    break;
                case RelocMemoryAddrLocRelI32:
                    if (rel.Addend == 0)
                    {
                        sb.Append("    .word ").Append(sym).Append(" - .\n");
                    }
                    else if (rel.Addend > 0)
                    {
                        sb.Append("    .word ").Append(sym).Append(" + ").Append(rel.Addend).Append(" - .\n");
                    }
                    else
                    {
                        sb.Append("    .word ").Append(sym).Append(" - ").Append(-(long)rel.Addend).Append(" - .\n");
                    }
                    break;
                default:
                    throw new InvalidDataException($"Unsupported WASM DATA relocation type {rel.RelocType} for symbol '{rel.SymbolName}'.");
            }
        }

        private static void EmitSymbolHeader(StringBuilder sb, WasmSymbol sym)
        {
            string formatted = FormatAsmSymbol(sym.Name);

            if ((sym.Flags & SymBindingLocal) == 0u)
            {
                if ((sym.Flags & SymBindingWeak) != 0u)
                {
                    sb.Append("    .weak ").Append(formatted).Append('\n');
                }
                else
                {
                    sb.Append("    .globl ").Append(formatted).Append('\n');
                }
            }

            sb.Append(formatted).Append(":\n");
        }

        private static int FindSegmentForPayloadOffset(List<WasmDataSegment> segments, uint payloadOffset)
        {
            for (int i = 0; i < segments.Count; i++)
            {
                uint start = segments[i].DataPayloadOffset;
                uint end = checked(start + (uint)segments[i].Bytes.Length);

                if (payloadOffset >= start && payloadOffset + 4u <= end)
                {
                    return i;
                }
            }

            return -1;
        }

        private static string FormatAsmSectionName(string name)
        {
            return FormatAsmSymbol(name);
        }

        private static string FormatAsmSymbol(string name)
        {
            bool needsQuotes = name.Length == 0;

            for (int i = 0; i < name.Length && !needsQuotes; i++)
            {
                char c = name[i];
                bool simple = (c >= 'A' && c <= 'Z') ||
                    (c >= 'a' && c <= 'z') ||
                    (c >= '0' && c <= '9') ||
                    c is '_' or '.' or '$';

                if (!simple || (i == 0 && c >= '0' && c <= '9'))
                {
                    needsQuotes = true;
                }
            }

            if (!needsQuotes)
            {
                return name;
            }

            StringBuilder sb = new(name.Length + 4);
            sb.Append('"');

            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];

                if (c is '"' or '\\')
                {
                    sb.Append('\\');
                }

                sb.Append(c);
            }

            sb.Append('"');

            return sb.ToString();
        }

        private static bool HasAddend(byte relocType)
        {
            return relocType is RelocMemoryAddrLeb
                or RelocMemoryAddrSleb
                or RelocMemoryAddrI32
                or RelocFunctionOffsetI32
                or RelocSectionOffsetI32
                or RelocMemoryAddrRelSleb
                or RelocMemoryAddrTlsSleb
                or RelocMemoryAddrLocRelI32;
        }

        private static bool IsBssSegmentName(string name)
        {
            return string.Equals(name, ".bss", StringComparison.Ordinal) ||
                name.StartsWith(".bss.", StringComparison.Ordinal);
        }

        private static void ParseCustomSection(
            ReadOnlySpan<byte> payload,
            List<string> importedFunctions,
            List<WasmSegmentInfo> segmentInfos,
            List<WasmSymbol> symbols,
            List<WasmRelocation> dataRelocations)
        {
            int pos = 0;
            string customName = ReadString(payload, ref pos);

            if (string.Equals(customName, "linking", StringComparison.Ordinal))
            {
                ParseLinkingSection(payload[pos..], importedFunctions, segmentInfos, symbols);
            }
            else if (string.Equals(customName, "reloc.DATA", StringComparison.Ordinal))
            {
                ParseRelocDataSection(payload[pos..], dataRelocations);
            }
        }

        private static void ParseDataSection(ReadOnlySpan<byte> payload, List<WasmDataSegment> segments)
        {
            int pos = 0;
            uint count = ReadVarUInt32(payload, ref pos);

            for (uint i = 0u; i < count; i++)
            {
                uint flags = ReadVarUInt32(payload, ref pos);

                if (flags == 0u)
                {
                    SkipInitExpr(payload, ref pos);
                }
                else if (flags == 2u)
                {
                    _ = ReadVarUInt32(payload, ref pos);
                    SkipInitExpr(payload, ref pos);
                }
                else if (flags != 1u)
                {
                    throw new InvalidDataException($"Unsupported WASM DATA segment flags {flags}.");
                }

                uint size = ReadVarUInt32(payload, ref pos);
                uint dataPayloadOffset = (uint)pos;
                byte[] bytes = ReadSpan(payload, ref pos, size).ToArray();

                segments.Add(new WasmDataSegment(dataPayloadOffset, bytes));
            }
        }

        private static void ParseImportSection(ReadOnlySpan<byte> payload, List<string> importedFunctions)
        {
            int pos = 0;
            uint count = ReadVarUInt32(payload, ref pos);

            for (uint i = 0u; i < count; i++)
            {
                _ = ReadString(payload, ref pos);
                string field = ReadString(payload, ref pos);
                byte kind = ReadByte(payload, ref pos);

                switch (kind)
                {
                    case 0:
                        _ = ReadVarUInt32(payload, ref pos);
                        importedFunctions.Add(field);
                        break;
                    case 1:
                        pos++;
                        SkipLimits(payload, ref pos);
                        break;
                    case 2:
                        SkipLimits(payload, ref pos);
                        break;
                    case 3:
                        pos += 2;
                        break;
                    case 4:
                        pos++;
                        _ = ReadVarUInt32(payload, ref pos);
                        break;
                    default:
                        throw new InvalidDataException($"Unsupported WASM import kind {kind}.");
                }
            }
        }

        private static void ParseLinkingSection(
            ReadOnlySpan<byte> payload,
            List<string> importedFunctions,
            List<WasmSegmentInfo> segmentInfos,
            List<WasmSymbol> symbols)
        {
            int pos = 0;
            uint version = ReadVarUInt32(payload, ref pos);

            if (version != 2u)
            {
                throw new InvalidDataException($"Unsupported WASM linking section version {version}; expected 2.");
            }

            while (pos < payload.Length)
            {
                byte subType = ReadByte(payload, ref pos);
                uint subSize = ReadVarUInt32(payload, ref pos);
                ReadOnlySpan<byte> subPayload = ReadSpan(payload, ref pos, subSize);

                if (subType == SubSectionSegmentInfo)
                {
                    int sp = 0;
                    uint count = ReadVarUInt32(subPayload, ref sp);

                    for (uint i = 0u; i < count; i++)
                    {
                        string name = ReadString(subPayload, ref sp);
                        uint alignP2 = ReadVarUInt32(subPayload, ref sp);
                        uint flags = ReadVarUInt32(subPayload, ref sp);
                        segmentInfos.Add(new WasmSegmentInfo(name, alignP2, flags));
                    }
                }
                else if (subType == SubSectionSymbolTable)
                {
                    int sp = 0;
                    uint count = ReadVarUInt32(subPayload, ref sp);

                    for (uint i = 0u; i < count; i++)
                    {
                        byte kind = ReadByte(subPayload, ref sp);
                        uint flags = ReadVarUInt32(subPayload, ref sp);
                        bool isUndefined = (flags & SymUndefined) != 0u;
                        bool hasExplicitName = (flags & SymExplicitName) != 0u;

                        switch (kind)
                        {
                            case SymKindFunction:
                            case SymKindGlobal:
                            case SymKindEvent:
                            case SymKindTable:
                            {
                                uint index = ReadVarUInt32(subPayload, ref sp);
                                string name;

                                if (!isUndefined || hasExplicitName)
                                {
                                    name = ReadString(subPayload, ref sp);
                                }
                                else if (kind == SymKindFunction && index < (uint)importedFunctions.Count)
                                {
                                    name = importedFunctions[(int)index];
                                }
                                else
                                {
                                    name = $"__wasm_sym_{i}";
                                }

                                symbols.Add(new WasmSymbol(kind, flags, name, isUndefined, 0u, 0u, 0u));
                                break;
                            }
                            case SymKindData:
                            {
                                string name = ReadString(subPayload, ref sp);
                                uint segIdx = 0u;
                                uint offset = 0u;
                                uint size = 0u;

                                if (!isUndefined)
                                {
                                    segIdx = ReadVarUInt32(subPayload, ref sp);
                                    offset = ReadVarUInt32(subPayload, ref sp);
                                    size = ReadVarUInt32(subPayload, ref sp);
                                }

                                symbols.Add(new WasmSymbol(kind, flags, name, isUndefined, segIdx, offset, size));
                                break;
                            }
                            case SymKindSection:
                            {
                                uint secIdx = ReadVarUInt32(subPayload, ref sp);
                                symbols.Add(new WasmSymbol(kind, flags, $"__wasm_sec_{secIdx}", isUndefined, 0u, 0u, 0u));
                                break;
                            }
                            default:
                                throw new InvalidDataException($"Unsupported WASM symbol kind {kind}.");
                        }
                    }
                }
            }
        }

        private static void ParseRelocDataSection(ReadOnlySpan<byte> payload, List<WasmRelocation> relocations)
        {
            int pos = 0;
            _ = ReadVarUInt32(payload, ref pos);
            uint count = ReadVarUInt32(payload, ref pos);

            for (uint i = 0u; i < count; i++)
            {
                byte relType = ReadByte(payload, ref pos);
                uint offset = ReadVarUInt32(payload, ref pos);
                uint symIndex = ReadVarUInt32(payload, ref pos);
                int addend = HasAddend(relType) ? ReadVarInt32(payload, ref pos) : 0;

                relocations.Add(new WasmRelocation(relType, offset, symIndex, addend));
            }
        }

        private static byte ReadByte(ReadOnlySpan<byte> data, ref int pos)
        {
            if ((uint)pos >= (uint)data.Length)
            {
                throw new InvalidDataException("Unexpected end of WebAssembly data while reading a byte.");
            }

            return data[pos++];
        }

        private static ReadOnlySpan<byte> ReadSpan(ReadOnlySpan<byte> data, ref int pos, uint length)
        {
            if ((uint)pos > (uint)data.Length || length > (uint)(data.Length - pos))
            {
                throw new InvalidDataException($"WebAssembly field of {length} bytes extends beyond the end of its enclosing section.");
            }

            ReadOnlySpan<byte> span = data.Slice(pos, (int)length);
            pos += (int)length;

            return span;
        }

        private static string ReadString(ReadOnlySpan<byte> data, ref int pos)
        {
            uint len = ReadVarUInt32(data, ref pos);

            return Encoding.UTF8.GetString(ReadSpan(data, ref pos, len));
        }

        private static int ReadVarInt32(ReadOnlySpan<byte> data, ref int pos)
        {
            int result = 0;
            int shift = 0;
            byte b;

            do
            {
                if (shift >= 35)
                {
                    throw new InvalidDataException("WebAssembly LEB128 value is longer than 5 bytes.");
                }

                b = ReadByte(data, ref pos);
                result |= (b & 0x7F) << shift;
                shift += 7;
            }
            while ((b & 0x80) != 0);

            if (shift < 32 && (b & 0x40) != 0)
            {
                result |= ~0 << shift;
            }

            return result;
        }

        private static uint ReadVarUInt32(ReadOnlySpan<byte> data, ref int pos)
        {
            uint result = 0u;
            int shift = 0;
            byte b;

            do
            {
                if (shift >= 35)
                {
                    throw new InvalidDataException("WebAssembly LEB128 value is longer than 5 bytes.");
                }

                b = ReadByte(data, ref pos);
                result |= (uint)(b & 0x7F) << shift;
                shift += 7;
            }
            while ((b & 0x80) != 0);

            return result;
        }

        private static void SkipInitExpr(ReadOnlySpan<byte> data, ref int pos)
        {
            while (pos < data.Length)
            {
                byte opcode = ReadByte(data, ref pos);

                if (opcode == 0x0B)
                {
                    return;
                }

                if (opcode == 0x41)
                {
                    _ = ReadVarInt32(data, ref pos);
                }
                else if (opcode == 0x42)
                {
                    while ((ReadByte(data, ref pos) & 0x80) != 0)
                    {
                    }
                }
                else if (opcode == 0x23)
                {
                    _ = ReadVarUInt32(data, ref pos);
                }
                else
                {
                    throw new InvalidDataException($"Unsupported WASM init expression opcode 0x{opcode:X2}.");
                }
            }

            throw new InvalidDataException("Unterminated WASM init expression.");
        }

        private static void SkipLimits(ReadOnlySpan<byte> data, ref int pos)
        {
            byte flags = ReadByte(data, ref pos);
            _ = ReadVarUInt32(data, ref pos);

            if ((flags & 1) != 0)
            {
                _ = ReadVarUInt32(data, ref pos);
            }
        }

        #endregion

        #region Nested Types

        private readonly record struct SegmentRelocation(int LocalOffset, byte RelocType, string SymbolName, int Addend);

        private readonly record struct WasmDataSegment(uint DataPayloadOffset, byte[] Bytes);

        private readonly record struct WasmRelocation(byte RelocType, uint PayloadOffset, uint SymbolIndex, int Addend);

        private readonly record struct WasmSegmentInfo(string Name, uint AlignP2, uint Flags);

        private readonly record struct WasmSymbol(
            byte Kind,
            uint Flags,
            string Name,
            bool IsUndefined,
            uint SegmentIndex,
            uint Offset,
            uint Size);

        #endregion
    }
}
