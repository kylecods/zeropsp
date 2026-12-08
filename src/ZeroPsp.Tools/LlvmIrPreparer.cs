using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace ZeroPsp.Tools
{
    /// <summary>
    /// Prepares NativeAOT-LLVM textual IR (<c>.ll</c>) shards for single-threaded MIPS32 PSP compilation and generates indirect P/Invoke cell stubs.
    /// </summary>
    /// <remarks>
    /// Strips <c>thread_local</c> qualifiers from external global declarations and emits a MIPS32 assembly file defining <c>cell.&lt;Symbol&gt;</c>
    /// pointers in per-symbol <c>.rodata</c> sections so <c>ld.lld --gc-sections</c> retains only referenced imports.
    /// </remarks>
    public static partial class LlvmIrPreparer
    {
        #region Public Methods

        /// <summary>
        /// Cleans a single LLVM IR text document and collects any referenced <c>@cell.&lt;Symbol&gt;</c> P/Invoke cell names.
        /// </summary>
        /// <param name="irText">The raw LLVM IR text.</param>
        /// <param name="cellSymbols">Destination set that receives discovered symbol names (without the <c>cell.</c> prefix).</param>
        /// <returns>
        /// The transformed LLVM IR text with external <c>thread_local</c> qualifiers removed.
        /// </returns>
        /// <example>
        /// <code>
        /// HashSet&lt;string&gt; cells = new(StringComparer.Ordinal);
        /// string cleaned = LlvmIrPreparer.PrepareText(rawIr, cells);
        /// </code>
        /// </example>
        /// <remarks>
        /// Line endings are preserved as LF (<c>\n</c>) for deterministic cross-platform LLVM compilation.
        /// </remarks>
        public static string PrepareText(string irText, ISet<string> cellSymbols)
        {
            ArgumentNullException.ThrowIfNull(irText);
            ArgumentNullException.ThrowIfNull(cellSymbols);

            string cleaned = ExternalThreadLocalRegex().Replace(irText, "$1 ");

            foreach (Match match in CellDeclarationRegex().Matches(cleaned))
            {
                string symbol = match.Groups["sym"].Value;

                if (!string.IsNullOrWhiteSpace(symbol))
                {
                    _ = cellSymbols.Add(symbol);
                }
            }

            return cleaned;
        }

        /// <summary>
        /// Prepares all <c>*.ll</c> files in <paramref name="irDirectory"/> in place and writes the deduplicated MIPS32 P/Invoke cell assembly to <paramref name="cellsAssemblyPath"/>.
        /// </summary>
        /// <param name="irDirectory">Directory containing lowered <c>.ll</c> files from NativeAOT-LLVM bitcode shards.</param>
        /// <param name="cellsAssemblyPath">Output path for the generated <c>.s</c> file defining <c>cell.&lt;Symbol&gt;</c> pointers.</param>
        /// <returns>
        /// The number of unique P/Invoke cell symbols emitted.
        /// </returns>
        /// <remarks>
        /// Throws <see cref="DirectoryNotFoundException"/> if <paramref name="irDirectory"/> does not exist.
        /// </remarks>
        public static int PrepareDirectory(string irDirectory, string cellsAssemblyPath)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(irDirectory);
            ArgumentException.ThrowIfNullOrWhiteSpace(cellsAssemblyPath);

            if (!Directory.Exists(irDirectory))
            {
                throw new DirectoryNotFoundException($"LLVM IR directory '{irDirectory}' was not found.");
            }

            string[] files = Directory.GetFiles(irDirectory, "*.ll", SearchOption.TopDirectoryOnly);
            Array.Sort(files, StringComparer.Ordinal);

            SortedSet<string> cellSymbols = new(StringComparer.Ordinal);

            for (int i = 0; i < files.Length; i++)
            {
                string raw = File.ReadAllText(files[i], Encoding.UTF8);
                string cleaned = PrepareText(raw, cellSymbols);
                File.WriteAllText(files[i], cleaned, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            }

            string assembly = BuildCellsAssembly(cellSymbols);
            string? outputDir = Path.GetDirectoryName(cellsAssemblyPath);

            if (!string.IsNullOrWhiteSpace(outputDir))
            {
                Directory.CreateDirectory(outputDir);
            }

            File.WriteAllText(cellsAssemblyPath, assembly, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

            return cellSymbols.Count;
        }

        #endregion

        #region Private Methods

        private static string BuildCellsAssembly(IEnumerable<string> symbols)
        {
            StringBuilder sb = new();
            sb.Append("    .set noreorder\n");

            foreach (string symbol in symbols)
            {
                sb.Append('\n');
                sb.Append("    .section .rodata.zeropsp.cell.").Append(symbol).Append(",\"a\",@progbits\n");
                sb.Append("    .p2align 2\n");
                sb.Append("    .globl cell.").Append(symbol).Append('\n');
                sb.Append("cell.").Append(symbol).Append(":\n");
                sb.Append("    .word ").Append(symbol).Append('\n');
            }

            return sb.ToString();
        }

        [GeneratedRegex(@"^@""?cell\.(?<sym>[A-Za-z_][A-Za-z0-9_$]*)""?\s*=\s*external\b", RegexOptions.Multiline | RegexOptions.CultureInvariant)]
        private static partial Regex CellDeclarationRegex();

        [GeneratedRegex(@"^(@(?:""(?:[^""\\]|\\.)*""|[-A-Za-z0-9_.$]+)\s*=\s*(?:external|extern_weak)(?:\s+(?:dso_local|dso_preemptable|default|hidden|protected|dllimport|dllexport))*)\s+thread_local(?:\([a-z]+\))?\s+", RegexOptions.Multiline | RegexOptions.CultureInvariant)]
        private static partial Regex ExternalThreadLocalRegex();

        #endregion
    }
}
