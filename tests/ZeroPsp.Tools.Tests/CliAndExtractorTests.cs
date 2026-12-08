using System;
using System.IO;

using FluentAssertions;

using Xunit;

namespace ZeroPsp.Tools.Tests
{
    public sealed class CliAndExtractorTests : IDisposable
    {
        #region Fields

        private readonly string _tempDir;

        #endregion

        #region Constructors

        public CliAndExtractorTests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "zeropsp-tools-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
        }

        #endregion

        #region Public Methods

        public void Dispose()
        {
            if (Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, recursive: true);
            }
        }

        [Fact]
        public void Cli_EndToEndPackagingPipeline_WritesValidSfoPrxPbpAndExtractsAsm()
        {
            string elfPath = Path.Combine(_tempDir, "app.elf");
            string prxPath = Path.Combine(_tempDir, "app.prx");
            string sfoPath = Path.Combine(_tempDir, "PARAM.SFO");
            string pbpPath = Path.Combine(_tempDir, "EBOOT.PBP");
            string genDir = Path.Combine(_tempDir, "gen");
            string asmDir = Path.Combine(_tempDir, "asm");

            File.WriteAllBytes(elfPath, SyntheticElfBuilder.BuildMipsElf(moduleName: "CliApp"));
            Directory.CreateDirectory(genDir);
            File.WriteAllText(
                Path.Combine(genDir, "ZeroPspGeneratedModuleInfo.g.cs"),
                "public const string ModuleInfoAssembly = @\"    .set noreorder\n    .ascii \"\"CliApp\"\"\n\";");
            File.WriteAllText(
                Path.Combine(genDir, "ZeroPspGeneratedStubs.g.cs"),
                "public const string StubsAssembly = @\"    .set noreorder\n    jr $ra\n    nop\n\";");

            using StringWriter stdout = new();
            using StringWriter stderr = new();

            int prxCode = Program.Execute(["prxgen", elfPath, prxPath], stdout, stderr);
            int sfoCode = Program.Execute(["mksfo", "Cli App", sfoPath, "--disc-id", "ZPSP99999"], stdout, stderr);
            int pbpCode = Program.Execute(["pack-pbp", pbpPath, sfoPath, "NULL", "NULL", "NULL", "NULL", "NULL", prxPath, "NULL"], stdout, stderr);
            int asmCode = Program.Execute(["extract-asm", genDir, asmDir], stdout, stderr);

            prxCode.Should().Be(0);
            sfoCode.Should().Be(0);
            pbpCode.Should().Be(0);
            asmCode.Should().Be(0);
            stderr.ToString().Should().BeEmpty();

            PbpArchive unpacked = PbpUnpacker.UnpackFromFile(pbpPath);
            SfoDocument sfoDoc = SfoReader.Read(unpacked.ParamSfo);
            sfoDoc.GetString("TITLE").Should().Be("Cli App");
            sfoDoc.GetString("DISC_ID").Should().Be("ZPSP99999");
            unpacked.DataPsp.Should().Equal(File.ReadAllBytes(prxPath));
            unpacked.Icon0Png.Should().BeEmpty();

            File.ReadAllText(Path.Combine(asmDir, "psp_module_info.s")).Should().Be("    .set noreorder\n    .ascii \"CliApp\"\n");
            File.ReadAllText(Path.Combine(asmDir, "psp_stubs.s")).Should().Be("    .set noreorder\n    jr $ra\n    nop\n");

            File.Delete(Path.Combine(genDir, "ZeroPspGeneratedStubs.g.cs"));
            int secondAsmCode = Program.Execute(["extract-asm", genDir, asmDir], stdout, stderr);
            secondAsmCode.Should().Be(0);
            File.Exists(Path.Combine(asmDir, "psp_module_info.s")).Should().BeTrue();
            File.Exists(Path.Combine(asmDir, "psp_stubs.s")).Should().BeFalse();
        }

        [Fact]
        public void Cli_InvalidCommandsAndMissingArguments_ReturnNonZeroWithErrorMessage()
        {
            using StringWriter stdout = new();
            using StringWriter stderr = new();

            int emptyCode = Program.Execute([], stdout, stderr);
            emptyCode.Should().Be(1);
            string expectedUsage =
                "ZeroPsp.Tools - Clean-Room PSP Packaging CLI" + Environment.NewLine +
                "Commands:" + Environment.NewLine +
                "  prxgen <input.elf> <output.prx>" + Environment.NewLine +
                "  mksfo <title> <output.sfo> [options]" + Environment.NewLine +
                "  pack-pbp <output.pbp> <param.sfo> <icon0|NULL> <icon1|NULL> <pic0|NULL> <pic1|NULL> <snd0|NULL> <data.psp> <data.psar|NULL>" + Environment.NewLine +
                "  extract-asm <generated-dir> <output-dir>" + Environment.NewLine +
                "  prepare-ir <ir-dir> <cells-output.s>" + Environment.NewLine +
                "  wasm-to-asm <input.bc> <output.s>" + Environment.NewLine;
            stderr.ToString().Should().Be(expectedUsage);

            stderr.GetStringBuilder().Clear();
            int unknownCode = Program.Execute(["bogus"], stdout, stderr);
            unknownCode.Should().Be(1);
            stderr.ToString().Should().Be("Error: Unknown command 'bogus'." + Environment.NewLine + expectedUsage);

            stderr.GetStringBuilder().Clear();
            int missingFileCode = Program.Execute(["prxgen", Path.Combine(_tempDir, "missing.elf"), Path.Combine(_tempDir, "out.prx")], stdout, stderr);
            missingFileCode.Should().Be(2);
            stderr.ToString().TrimEnd().Should().Be($"Error: Input ELF file '{Path.Combine(_tempDir, "missing.elf")}' was not found.");
        }

        #endregion
    }
}
