using System;
using System.Globalization;
using System.IO;

namespace ZeroPsp.Tools
{
    /// <summary>
    /// Entry point for the clean-room <c>ZeroPsp.Tools</c> CLI (<c>prxgen</c>, <c>mksfo</c>, <c>pack-pbp</c>, <c>extract-asm</c>).
    /// </summary>
    /// <remarks>
    /// Validates all command-line arguments fail-first and returns zero on success or non-zero exit codes on invalid input or binary format errors.
    /// </remarks>
    public static class Program
    {
        #region Public Methods

        /// <summary>
        /// Dispatches CLI subcommands for PSP binary generation and packaging.
        /// </summary>
        /// <param name="args">Command-line arguments starting with the subcommand name.</param>
        /// <returns>
        /// <c>0</c> on success; non-zero on validation or I/O failure.
        /// </returns>
        /// <remarks>
        /// Supported subcommands are <c>prxgen</c>, <c>mksfo</c>, <c>pack-pbp</c>, and <c>extract-asm</c>.
        /// </remarks>
        public static int Main(string[] args)
        {
            ArgumentNullException.ThrowIfNull(args);

            return Execute(args, Console.Out, Console.Error);
        }

        #endregion

        #region Internal Methods

        internal static int Execute(string[] args, TextWriter stdout, TextWriter stderr)
        {
            ArgumentNullException.ThrowIfNull(args);
            ArgumentNullException.ThrowIfNull(stdout);
            ArgumentNullException.ThrowIfNull(stderr);

            if (args.Length == 0)
            {
                WriteUsage(stderr);

                return 1;
            }

            string command = args[0];
            string[] commandArgs = args[1..];

            try
            {
                return command switch
                {
                    "prxgen" => RunPrxGen(commandArgs, stdout, stderr),
                    "mksfo" => RunMkSfo(commandArgs, stdout, stderr),
                    "pack-pbp" => RunPackPbp(commandArgs, stdout, stderr),
                    "extract-asm" => RunExtractAsm(commandArgs, stdout, stderr),
                    "prepare-ir" => RunPrepareIr(commandArgs, stdout, stderr),
                    "wasm-to-asm" => RunWasmToAsm(commandArgs, stdout, stderr),
                    "--help" or "-h" or "help" => RunHelp(stdout),
                    _ => UnknownCommand(command, stderr)
                };
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidDataException or InvalidOperationException or IOException or UnauthorizedAccessException)
            {
                stderr.WriteLine($"Error: {ex.Message}");

                return 2;
            }
        }

        #endregion

        #region Private Methods

        private static uint ParseUInt32Option(string optionName, string rawValue)
        {
            if (rawValue.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                if (uint.TryParse(rawValue[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint hexVal))
                {
                    return hexVal;
                }
            }
            else if (uint.TryParse(rawValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out uint decVal))
            {
                return decVal;
            }

            throw new ArgumentException($"Invalid unsigned 32-bit integer '{rawValue}' for option '{optionName}'.", nameof(rawValue));
        }

        private static byte[] ReadOptionalSection(string pathOrNull)
        {
            if (string.Equals(pathOrNull, "NULL", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(pathOrNull, "-", StringComparison.Ordinal))
            {
                return [];
            }

            if (!File.Exists(pathOrNull))
            {
                throw new FileNotFoundException($"PBP input file '{pathOrNull}' was not found.", pathOrNull);
            }

            return File.ReadAllBytes(pathOrNull);
        }

        private static byte[] ReadRequiredSection(string path, string slotName)
        {
            if (string.Equals(path, "NULL", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(path, "-", StringComparison.Ordinal))
            {
                throw new ArgumentException($"Required PBP slot '{slotName}' cannot be NULL.", nameof(path));
            }

            if (!File.Exists(path))
            {
                throw new FileNotFoundException($"Required PBP slot '{slotName}' file '{path}' was not found.", path);
            }

            return File.ReadAllBytes(path);
        }

        private static int RunExtractAsm(string[] args, TextWriter stdout, TextWriter stderr)
        {
            if (args.Length != 2)
            {
                stderr.WriteLine("Usage: ZeroPsp.Tools extract-asm <generated-dir> <output-dir>");

                return 1;
            }

            int count = AssemblyExtractor.ExtractFromDirectory(args[0], args[1]);
            stdout.WriteLine($"Extracted {count} assembly file(s) to '{args[1]}'.");

            return 0;
        }

        private static int RunHelp(TextWriter stdout)
        {
            WriteUsage(stdout);

            return 0;
        }

        private static int RunMkSfo(string[] args, TextWriter stdout, TextWriter stderr)
        {
            if (args.Length < 2)
            {
                stderr.WriteLine("Usage: ZeroPsp.Tools mksfo <title> <output.sfo> [--disc-id <id>] [--disc-version <ver>] [--category <cat>] [--system-ver <ver>] [--bootable <uint>] [--parental-level <uint>] [--region <uint>]");

                return 1;
            }

            string title = args[0];
            string outputPath = args[1];
            string discId = "UCJS10041";
            string discVersion = "1.00";
            string category = "MG";
            string systemVersion = "1.00";
            uint bootable = 1u;
            uint parentalLevel = 1u;
            uint region = 0x8000u;

            for (int i = 2; i < args.Length; i++)
            {
                string flag = args[i];

                if ((i + 1) >= args.Length)
                {
                    stderr.WriteLine($"Error: Option '{flag}' requires a value.");

                    return 1;
                }

                string value = args[++i];

                switch (flag)
                {
                    case "--disc-id":
                        discId = value;
                        break;
                    case "--disc-version":
                        discVersion = value;
                        break;
                    case "--category":
                        category = value;
                        break;
                    case "--system-ver":
                        systemVersion = value;
                        break;
                    case "--bootable":
                        bootable = ParseUInt32Option(flag, value);
                        break;
                    case "--parental-level":
                        parentalLevel = ParseUInt32Option(flag, value);
                        break;
                    case "--region":
                        region = ParseUInt32Option(flag, value);
                        break;
                    default:
                        stderr.WriteLine($"Error: Unknown mksfo option '{flag}'.");

                        return 1;
                }
            }

            SfoDocument document = SfoDocument.CreateHomebrew(
                title,
                discId,
                discVersion,
                category,
                bootable,
                parentalLevel,
                systemVersion,
                region);

            SfoWriter.WriteToFile(document, outputPath);
            stdout.WriteLine($"Wrote PARAM.SFO to '{outputPath}'.");

            return 0;
        }

        private static int RunPackPbp(string[] args, TextWriter stdout, TextWriter stderr)
        {
            if (args.Length != 9)
            {
                stderr.WriteLine("Usage: ZeroPsp.Tools pack-pbp <output.pbp> <param.sfo> <icon0.png|NULL> <icon1.pmf|NULL> <pic0.png|NULL> <pic1.png|NULL> <snd0.at3|NULL> <data.psp> <data.psar|NULL>");

                return 1;
            }

            string outputPath = args[0];
            byte[] paramSfo = ReadRequiredSection(args[1], "PARAM.SFO");
            byte[] icon0 = ReadOptionalSection(args[2]);
            byte[] icon1 = ReadOptionalSection(args[3]);
            byte[] pic0 = ReadOptionalSection(args[4]);
            byte[] pic1 = ReadOptionalSection(args[5]);
            byte[] snd0 = ReadOptionalSection(args[6]);
            byte[] dataPsp = ReadRequiredSection(args[7], "DATA.PSP");
            byte[] dataPsar = ReadOptionalSection(args[8]);

            PbpArchive archive = new(paramSfo, dataPsp, icon0, icon1, pic0, pic1, snd0, dataPsar);
            PbpPacker.PackToFile(archive, outputPath);
            stdout.WriteLine($"Wrote EBOOT.PBP to '{outputPath}'.");

            return 0;
        }

        private static int RunPrepareIr(string[] args, TextWriter stdout, TextWriter stderr)
        {
            if (args.Length != 2)
            {
                stderr.WriteLine("Usage: ZeroPsp.Tools prepare-ir <ir-dir> <cells-output.s>");

                return 1;
            }

            int cellCount = LlvmIrPreparer.PrepareDirectory(args[0], args[1]);
            stdout.WriteLine($"Prepared LLVM IR in '{args[0]}' and emitted {cellCount} P/Invoke cell(s) to '{args[1]}'.");

            return 0;
        }

        private static int RunPrxGen(string[] args, TextWriter stdout, TextWriter stderr)
        {
            if (args.Length != 2)
            {
                stderr.WriteLine("Usage: ZeroPsp.Tools prxgen <input.elf> <output.prx>");

                return 1;
            }

            string inputElf = args[0];
            string outputPrx = args[1];

            if (!File.Exists(inputElf))
            {
                stderr.WriteLine($"Error: Input ELF file '{inputElf}' was not found.");

                return 2;
            }

            PrxGenerator.ConvertFile(inputElf, outputPrx);
            stdout.WriteLine($"Converted '{inputElf}' to PSP PRX '{outputPrx}'.");

            return 0;
        }

        private static int RunWasmToAsm(string[] args, TextWriter stdout, TextWriter stderr)
        {
            if (args.Length != 2)
            {
                stderr.WriteLine("Usage: ZeroPsp.Tools wasm-to-asm <input.bc> <output.s>");

                return 1;
            }

            string inputWasm = args[0];
            string outputAsm = args[1];

            if (!File.Exists(inputWasm))
            {
                stderr.WriteLine($"Error: Input WebAssembly object file '{inputWasm}' was not found.");

                return 2;
            }

            WasmObjectToAsm.ConvertFile(inputWasm, outputAsm);
            stdout.WriteLine($"Converted WASM data object '{inputWasm}' to MIPS32 assembly '{outputAsm}'.");

            return 0;
        }

        private static int UnknownCommand(string command, TextWriter stderr)
        {
            stderr.WriteLine($"Error: Unknown command '{command}'.");
            WriteUsage(stderr);

            return 1;
        }

        private static void WriteUsage(TextWriter writer)
        {
            writer.WriteLine("ZeroPsp.Tools - Clean-Room PSP Packaging CLI");
            writer.WriteLine("Commands:");
            writer.WriteLine("  prxgen <input.elf> <output.prx>");
            writer.WriteLine("  mksfo <title> <output.sfo> [options]");
            writer.WriteLine("  pack-pbp <output.pbp> <param.sfo> <icon0|NULL> <icon1|NULL> <pic0|NULL> <pic1|NULL> <snd0|NULL> <data.psp> <data.psar|NULL>");
            writer.WriteLine("  extract-asm <generated-dir> <output-dir>");
            writer.WriteLine("  prepare-ir <ir-dir> <cells-output.s>");
            writer.WriteLine("  wasm-to-asm <input.bc> <output.s>");
        }

        #endregion
    }
}
