using System;
using System.IO;
using System.Text;

namespace ZeroPsp.Tools
{
    /// <summary>
    /// Extracts deterministic MIPS32 assembly sources from Roslyn-generated <c>ZeroPsp</c> files for MSBuild native assembly compilation.
    /// </summary>
    /// <remarks>
    /// Reads <c>ModuleInfoAssembly</c> and <c>StubsAssembly</c> verbatim string constants emitted by <c>ZeroPsp.Generators</c>.
    /// </remarks>
    public static class AssemblyExtractor
    {
        #region Fields

        private const string ModuleInfoFileName = "psp_module_info.s";
        private const string ModuleInfoMarker = "public const string ModuleInfoAssembly = @\"";
        private const string StubsFileName = "psp_stubs.s";
        private const string StubsMarker = "public const string StubsAssembly = @\"";

        #endregion

        #region Public Methods

        /// <summary>
        /// Scans <paramref name="generatedDirectory"/> for <c>ZeroPsp</c> generated C# files and writes <c>psp_module_info.s</c> and <c>psp_stubs.s</c> to <paramref name="outputDirectory"/>.
        /// </summary>
        /// <param name="generatedDirectory">The directory containing Roslyn <c>EmitCompilerGeneratedFiles</c> output.</param>
        /// <param name="outputDirectory">The destination directory for extracted <c>.s</c> files.</param>
        /// <returns>
        /// The number of assembly files written.
        /// </returns>
        /// <remarks>
        /// Searches recursively in ordinal path order and removes stale <c>psp_module_info.s</c> or <c>psp_stubs.s</c> files when not emitted in the current pass.
        /// </remarks>
        public static int ExtractFromDirectory(string generatedDirectory, string outputDirectory)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(generatedDirectory);
            ArgumentException.ThrowIfNullOrWhiteSpace(outputDirectory);

            if (!Directory.Exists(generatedDirectory))
            {
                throw new DirectoryNotFoundException($"Generated source directory '{generatedDirectory}' was not found.");
            }

            Directory.CreateDirectory(outputDirectory);

            int written = 0;
            bool wroteModuleInfo = false;
            bool wroteStubs = false;

            string[] csFiles = Directory.GetFiles(generatedDirectory, "*.g.cs", SearchOption.AllDirectories);
            Array.Sort(csFiles, StringComparer.Ordinal);

            string moduleInfoOutputPath = Path.Combine(outputDirectory, ModuleInfoFileName);
            string stubsOutputPath = Path.Combine(outputDirectory, StubsFileName);

            for (int i = 0; i < csFiles.Length; i++)
            {
                string content = File.ReadAllText(csFiles[i], Encoding.UTF8);

                if (TryExtractVerbatimConstant(content, ModuleInfoMarker, out string moduleInfoAsm))
                {
                    File.WriteAllText(moduleInfoOutputPath, moduleInfoAsm, new UTF8Encoding(false));
                    wroteModuleInfo = true;
                    written++;
                }

                if (TryExtractVerbatimConstant(content, StubsMarker, out string stubsAsm))
                {
                    File.WriteAllText(stubsOutputPath, stubsAsm, new UTF8Encoding(false));
                    wroteStubs = true;
                    written++;
                }
            }

            if (!wroteModuleInfo && File.Exists(moduleInfoOutputPath))
            {
                File.Delete(moduleInfoOutputPath);
            }

            if (!wroteStubs && File.Exists(stubsOutputPath))
            {
                File.Delete(stubsOutputPath);
            }

            return written;
        }

        /// <summary>
        /// Extracts a C# verbatim string constant value starting immediately after <paramref name="marker"/>.
        /// </summary>
        /// <param name="source">The C# source text.</param>
        /// <param name="marker">The constant declaration prefix ending with <c>@"</c>.</param>
        /// <param name="value">When this method returns, contains the unescaped string value if found.</param>
        /// <returns>
        /// <see langword="true"/> if the constant was found and parsed; otherwise, <see langword="false"/>.
        /// </returns>
        /// <remarks>
        /// Handles doubled quote escape sequences (<c>""</c>) inside verbatim string literals.
        /// </remarks>
        public static bool TryExtractVerbatimConstant(string source, string marker, out string value)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentException.ThrowIfNullOrWhiteSpace(marker);

            int startIndex = source.IndexOf(marker, StringComparison.Ordinal);

            if (startIndex < 0)
            {
                value = string.Empty;

                return false;
            }

            int cursor = startIndex + marker.Length;
            StringBuilder builder = new();

            while (cursor < source.Length)
            {
                char current = source[cursor];

                if (current == '"')
                {
                    if ((cursor + 1) < source.Length && source[cursor + 1] == '"')
                    {
                        builder.Append('"');
                        cursor += 2;
                        continue;
                    }

                    value = builder.ToString();

                    return true;
                }

                builder.Append(current);
                cursor++;
            }

            throw new InvalidDataException($"Unterminated verbatim string literal after marker '{marker}'.");
        }

        #endregion
    }
}
