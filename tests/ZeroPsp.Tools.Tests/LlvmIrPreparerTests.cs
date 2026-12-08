using System;
using System.Collections.Generic;
using System.IO;

using FluentAssertions;

using Xunit;

namespace ZeroPsp.Tools.Tests
{
    public sealed class LlvmIrPreparerTests
    {
        #region Public Methods

        [Fact]
        public void PrepareDirectory_StripsExternalThreadLocalAndEmitsDeduplicatedCellsAssembly()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "zeropsp-ir-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);

            try
            {
                string ir0 = "@RhpExceptionThrown = external thread_local global i32\n" +
                    "@cell.sceDisplaySetMode = external global ptr\n" +
                    "@\"cell.sceIoWrite\" = external global ptr\n";

                string ir1 = "@RhpExceptionThrown = external thread_local global i32\n" +
                    "@cell.sceDisplaySetMode = external global ptr\n" +
                    "@cell.sceDisplayWaitVblankStart = external global ptr\n";

                string file0 = Path.Combine(tempDir, "App.0.ll");
                string file1 = Path.Combine(tempDir, "App.1.ll");
                string cellsPath = Path.Combine(tempDir, "zeropsp_cells.s");

                File.WriteAllText(file0, ir0);
                File.WriteAllText(file1, ir1);

                int count = LlvmIrPreparer.PrepareDirectory(tempDir, cellsPath);

                count.Should().Be(3);

                File.ReadAllText(file0).Should().Be(
                    "@RhpExceptionThrown = external global i32\n" +
                    "@cell.sceDisplaySetMode = external global ptr\n" +
                    "@\"cell.sceIoWrite\" = external global ptr\n");

                File.ReadAllText(file1).Should().Be(
                    "@RhpExceptionThrown = external global i32\n" +
                    "@cell.sceDisplaySetMode = external global ptr\n" +
                    "@cell.sceDisplayWaitVblankStart = external global ptr\n");

                string expectedAsm =
                    "    .set noreorder\n\n" +
                    "    .section .rodata.zeropsp.cell.sceDisplaySetMode,\"a\",@progbits\n" +
                    "    .p2align 2\n" +
                    "    .globl cell.sceDisplaySetMode\n" +
                    "cell.sceDisplaySetMode:\n" +
                    "    .word sceDisplaySetMode\n\n" +
                    "    .section .rodata.zeropsp.cell.sceDisplayWaitVblankStart,\"a\",@progbits\n" +
                    "    .p2align 2\n" +
                    "    .globl cell.sceDisplayWaitVblankStart\n" +
                    "cell.sceDisplayWaitVblankStart:\n" +
                    "    .word sceDisplayWaitVblankStart\n\n" +
                    "    .section .rodata.zeropsp.cell.sceIoWrite,\"a\",@progbits\n" +
                    "    .p2align 2\n" +
                    "    .globl cell.sceIoWrite\n" +
                    "cell.sceIoWrite:\n" +
                    "    .word sceIoWrite\n";

                File.ReadAllText(cellsPath).Should().Be(expectedAsm);
            }
            finally
            {
                if (Directory.Exists(tempDir))
                {
                    Directory.Delete(tempDir, recursive: true);
                }
            }
        }

        [Fact]
        public void CliPrepareIr_MissingDirectory_ReturnsExitCodeTwo()
        {
            using StringWriter stdout = new();
            using StringWriter stderr = new();

            string missingDir = Path.Combine(Path.GetTempPath(), "zeropsp-missing-" + Guid.NewGuid().ToString("N"));
            int exitCode = Program.Execute(["prepare-ir", missingDir, Path.Combine(missingDir, "cells.s")], stdout, stderr);

            exitCode.Should().Be(2);
            stderr.ToString().Should().Be($"Error: LLVM IR directory '{missingDir}' was not found.{Environment.NewLine}");
        }

        [Fact]
        public void PrepareText_StripsThreadLocalFromQuotedDecoratedAndWeakExternalDeclarationsOnly()
        {
            string ir =
                "@\"__tls<Foo_Bar>\" = external thread_local global ptr\n" +
                "@tls-dash = external dso_local thread_local(localexec) global i32\n" +
                "@weak_tls = extern_weak hidden thread_local(initialexec) global i32\n" +
                "@defined_tls = thread_local global i32 0\n" +
                "@plain = external global i32\n";

            HashSet<string> cells = new(StringComparer.Ordinal);

            string cleaned = LlvmIrPreparer.PrepareText(ir, cells);

            cleaned.Should().Be(
                "@\"__tls<Foo_Bar>\" = external global ptr\n" +
                "@tls-dash = external dso_local global i32\n" +
                "@weak_tls = extern_weak hidden global i32\n" +
                "@defined_tls = thread_local global i32 0\n" +
                "@plain = external global i32\n");
            cells.Should().BeEmpty();
        }

        #endregion
    }
}
