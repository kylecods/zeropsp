using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Runtime.InteropServices;

using FluentAssertions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

using Xunit;

using ZeroPsp.Core;
using ZeroPsp.Gu;
using ZeroPsp.Sys;

namespace ZeroPsp.Generators.Tests
{
    public sealed class PspSdkGeneratorTests
    {
        #region Public Methods

        [Fact]
        public void ConsumerModuleReferencingZeroPspSys_EmitsReferencedLibraryStubs()
        {
            string source = """
                using ZeroPsp.Sys;

                [assembly: PspModule("ConsumerApp")]

                namespace ConsumerApp
                {
                    public static class Entry
                    {
                        public static void Run()
                        {
                            _ = SceDisplay.sceDisplayWaitVblankStart();
                            LoadExecForUser.sceKernelExitGame();
                        }
                    }
                }
                """;

            GeneratorDriverRunResult runResult = RunGenerator(source, out Compilation outputCompilation);

            runResult.Diagnostics.Should().BeEmpty();
            outputCompilation.GetDiagnostics().Where(static d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();

            runResult.GeneratedTrees.Select(static t => System.IO.Path.GetFileName(t.FilePath)).Should().Equal(
                "ZeroPspGeneratedModuleInfo.g.cs",
                "ZeroPspGeneratedStubs.g.cs");

            string stubsFile = NormalizeLineEndings(runResult.GeneratedTrees[1].GetText().ToString());
            string marker = "public const string StubsAssembly = @\"";
            int start = stubsFile.IndexOf(marker, StringComparison.Ordinal);
            start.Should().BeGreaterThan(0);

            string[] stubLines = stubsFile[(start + marker.Length)..]
                .Split('\n')
                .Where(static line => line.StartsWith("__lib_name_", StringComparison.Ordinal) || line.StartsWith("    .word 0x", StringComparison.Ordinal))
                .ToArray();

            stubLines.Should().ContainInOrder(
                "__lib_name_IoFileMgrForUser:",
                "__lib_name_LoadExecForUser:",
                "    .word 0x05572A5F",
                "    .word 0x4AC57943",
                "__lib_name_SysMemUserForUser:",
                "__lib_name_ThreadManForUser:",
                "__lib_name_UtilsForUser:",
                "__lib_name_sceAudio:",
                "__lib_name_sceCtrl:",
                "__lib_name_sceDisplay:",
                "__lib_name_sceGe_user:",
                "__lib_name_scePower:",
                "__lib_name_sceRtc:",
                "__lib_name_sceUtility:");

            string[] allLibLabels = stubsFile
                .Split('\n')
                .Where(static line => line.StartsWith("__lib_name_", StringComparison.Ordinal))
                .ToArray();

            allLibLabels.Should().Equal(
                "__lib_name_IoFileMgrForUser:",
                "__lib_name_LoadExecForUser:",
                "__lib_name_SysMemUserForUser:",
                "__lib_name_ThreadManForUser:",
                "__lib_name_UtilsForUser:",
                "__lib_name_sceAudio:",
                "__lib_name_sceCtrl:",
                "__lib_name_sceDisplay:",
                "__lib_name_sceGe_user:",
                "__lib_name_scePower:",
                "__lib_name_sceRtc:",
                "__lib_name_sceUtility:");
        }

        [Fact]
        public void Diagnostics_ReportsExactCodesForInvalidDeclarations()
        {
            string source = """
                using ZeroPsp.Sys;

                [assembly: PspModule("ThisModuleNameIsWayTooLong28B")]

                namespace BrokenApp
                {
                    [PspLibrary("bad lib")]
                    public static partial class BadLibName
                    {
                    }

                    [PspLibrary("sceCtrl")]
                    public static class NonPartialLib
                    {
                    }

                    [PspLibrary("sceDisplay")]
                    public static partial class DuplicateAndBadMethodLib
                    {
                        [PspImport(Nid = 0x11112222u)]
                        public static partial int FirstFunc();

                        [PspImport(Nid = 0x11112222u)]
                        public static partial int SecondFunc();

                        [PspImport(Nid = 0x33334444u)]
                        public static int NonPartialMethod() => 0;

                        [PspImport(Nid = 0x55556666u)]
                        public int InstanceMethod() => 0;

                        [PspImport(Nid = 0x77779999u)]
                        public static partial void GenericMethod<T>();

                        [PspImport(Nid = 0x88889999u, EntryPoint = "bad entry!")]
                        public static partial void BadEntryPoint();

                        [PspImport(Nid = 0x99990001u, EntryPoint = "SharedSymbol")]
                        public static partial void AliasOne();

                        [PspImport(Nid = 0x99990002u, EntryPoint = "SharedSymbol")]
                        public static partial void AliasTwo();
                    }

                    [PspLibrary("sceDisplay")]
                    public static partial class SecondDisplayPart
                    {
                        [PspImport(Nid = 0x11112222u)]
                        public static partial int CrossClassDuplicateNid();
                    }

                    public static partial class OuterHost
                    {
                        [PspLibrary("sceRtc")]
                        public static partial class NestedLibrary
                        {
                        }
                    }

                    public static partial class MissingLibraryAttr
                    {
                        [PspImport(Nid = 0x77778888u)]
                        public static partial void OrphanMethod();
                    }
                }
                """;

            GeneratorDriverRunResult runResult = RunGenerator(source, out _);

            (string Id, DiagnosticSeverity Severity, string Message)[] actualDiagnostics = runResult.Diagnostics
                .OrderBy(static d => d.Id, StringComparer.Ordinal)
                .ThenBy(static d => d.GetMessage(), StringComparer.Ordinal)
                .Select(static d => (d.Id, d.Severity, d.GetMessage()))
                .ToArray();

            actualDiagnostics.Should().Equal(
                ("ZPSP001", DiagnosticSeverity.Error, "PSP module name 'ThisModuleNameIsWayTooLong28B' is invalid; it must be non-whitespace ASCII and at most 27 bytes"),
                ("ZPSP002", DiagnosticSeverity.Error, "PSP library name 'bad lib' is invalid; it must be non-whitespace printable ASCII without spaces"),
                ("ZPSP003", DiagnosticSeverity.Error, "Duplicate PSP import NID 0x11112222 in library 'sceDisplay'"),
                ("ZPSP003", DiagnosticSeverity.Error, "Duplicate PSP import NID 0x11112222 in library 'sceDisplay'"),
                ("ZPSP004", DiagnosticSeverity.Error, "Invalid [PspImport] on method 'AliasTwo': duplicate native entry point symbol 'SharedSymbol'"),
                ("ZPSP004", DiagnosticSeverity.Error, "Invalid [PspImport] on method 'BadEntryPoint': entry point 'bad entry!' is not a valid MIPS assembly symbol"),
                ("ZPSP004", DiagnosticSeverity.Error, "Invalid [PspImport] on method 'GenericMethod': generic [PspImport] methods are not supported"),
                ("ZPSP004", DiagnosticSeverity.Error, "Invalid [PspImport] on method 'InstanceMethod': method must be static and either partial or extern"),
                ("ZPSP004", DiagnosticSeverity.Error, "Invalid [PspImport] on method 'NonPartialMethod': method must be static and either partial or extern"),
                ("ZPSP005", DiagnosticSeverity.Error, "Class 'MissingLibraryAttr' must be a non-generic top-level partial class annotated with [PspLibrary]"),
                ("ZPSP005", DiagnosticSeverity.Error, "Class 'NestedLibrary' must be a non-generic top-level partial class annotated with [PspLibrary]"),
                ("ZPSP005", DiagnosticSeverity.Error, "Class 'NonPartialLib' must be a non-generic top-level partial class annotated with [PspLibrary]"));
        }

        [Fact]
        public void EntryPoint_GlobalNamespaceAndIncrementalCaching_GeneratesAndCachesCleanly()
        {
            string source = """
                using ZeroPsp.Core;
                using ZeroPsp.Sys;

                [assembly: PspModule("GlobalCacheApp")]

                [PspEntryPoint]
                public sealed class GlobalApp : PspApp
                {
                    protected override void OnFrame(PspFrameContext frame)
                    {
                    }
                }
                """;

            SyntaxTree tree1 = CSharpSyntaxTree.ParseText(source);
            CSharpCompilation comp1 = CreateCompilation([tree1], OutputKind.ConsoleApplication, allowUnsafe: false);
            PspSdkGenerator generator = new();
            GeneratorDriver driver1 = CSharpGeneratorDriver.Create(
                generators: [generator.AsSourceGenerator()],
                driverOptions: new GeneratorDriverOptions(default, trackIncrementalGeneratorSteps: true));

            driver1 = driver1.RunGenerators(comp1);
            GeneratorDriverRunResult result1 = driver1.GetRunResult();
            result1.Diagnostics.Should().BeEmpty();

            string entryText = NormalizeLineEndings(result1.GeneratedTrees[1].GetText().ToString());
            entryText.Should().Be(
                "// <auto-generated/>\n" +
                "#nullable enable\n\n" +
                "namespace ZeroPsp.Generated\n" +
                "{\n" +
                "    internal static class ZeroPspGeneratedEntryPoint\n" +
                "    {\n" +
                "        #region Public Methods\n\n" +
                "        public static void Main()\n" +
                "        {\n" +
                "            using (global::GlobalApp app = new global::GlobalApp())\n" +
                "            {\n" +
                "                app.Run();\n" +
                "            }\n" +
                "        }\n\n" +
                "        [global::System.Runtime.InteropServices.UnmanagedCallersOnly(\n" +
                "            CallConvs = [typeof(global::System.Runtime.CompilerServices.CallConvCdecl)],\n" +
                "            EntryPoint = \"Program_Main\")]\n" +
                "        public static void Program_Main()\n" +
                "        {\n" +
                "            Main();\n" +
                "        }\n\n" +
                "        #endregion\n" +
                "    }\n" +
                "}\n");

            SyntaxTree tree2 = CSharpSyntaxTree.ParseText("// unrelated trivia\nnamespace UnrelatedHelper { public static class Util { } }");
            CSharpCompilation comp2 = comp1.AddSyntaxTrees(tree2);
            GeneratorDriver driver2 = driver1.RunGenerators(comp2);
            GeneratorDriverRunResult result2 = driver2.GetRunResult();

            result2.Results[0].TrackedOutputSteps
                .SelectMany(static kv => kv.Value)
                .SelectMany(static s => s.Outputs)
                .Select(static o => o.Reason)
                .Should().AllBeEquivalentTo(IncrementalStepRunReason.Cached);
        }

        [Fact]
        public void EntryPoint_InvalidAndMultipleDeclarations_ReportExactZpsp006AndZpsp007()
        {
            string invalidSource = """
                using ZeroPsp.Core;
                using ZeroPsp.Sys;

                namespace BrokenEntries
                {
                    [PspEntryPoint]
                    public sealed class NotAPspApp
                    {
                    }

                    [PspEntryPoint]
                    public abstract class AbstractApp : PspApp
                    {
                    }

                    [PspEntryPoint]
                    public static class StaticApp
                    {
                    }

                    [PspEntryPoint]
                    public sealed class GenericApp<T> : PspApp
                    {
                        protected override void OnFrame(PspFrameContext frame)
                        {
                        }
                    }

                    [PspEntryPoint]
                    internal sealed class InternalApp : PspApp
                    {
                        protected override void OnFrame(PspFrameContext frame)
                        {
                        }
                    }

                    [PspEntryPoint]
                    public sealed class NoDefaultCtorApp : PspApp
                    {
                        public NoDefaultCtorApp(int value)
                        {
                        }

                        protected override void OnFrame(PspFrameContext frame)
                        {
                        }
                    }

                    public static class OuterContainer
                    {
                        [PspEntryPoint]
                        public sealed class NestedApp : PspApp
                        {
                            protected override void OnFrame(PspFrameContext frame)
                            {
                            }
                        }
                    }
                }
                """;

            GeneratorDriverRunResult invalidResult = RunGenerator(invalidSource, OutputKind.DynamicallyLinkedLibrary, allowUnsafe: false, out _);
            invalidResult.Diagnostics.Select(static d => $"{d.Id}: {d.GetMessage()}").OrderBy(static s => s, StringComparer.Ordinal).Should().Equal(
                "ZPSP006: Class 'BrokenEntries.AbstractApp' annotated with [PspEntryPoint] must not be abstract",
                "ZPSP006: Class 'BrokenEntries.GenericApp<T>' annotated with [PspEntryPoint] must not be generic",
                "ZPSP006: Class 'BrokenEntries.InternalApp' annotated with [PspEntryPoint] must be public",
                "ZPSP006: Class 'BrokenEntries.NoDefaultCtorApp' annotated with [PspEntryPoint] must declare a public parameterless constructor",
                "ZPSP006: Class 'BrokenEntries.NotAPspApp' annotated with [PspEntryPoint] must derive from ZeroPsp.Core.PspApp",
                "ZPSP006: Class 'BrokenEntries.OuterContainer.NestedApp' annotated with [PspEntryPoint] must be a top-level class",
                "ZPSP006: Class 'BrokenEntries.StaticApp' annotated with [PspEntryPoint] must not be static",
                "ZPSP007: Multiple classes are annotated with [PspEntryPoint]; only one application entry point is allowed, found 'BrokenEntries.GenericApp<T>'",
                "ZPSP007: Multiple classes are annotated with [PspEntryPoint]; only one application entry point is allowed, found 'BrokenEntries.InternalApp'",
                "ZPSP007: Multiple classes are annotated with [PspEntryPoint]; only one application entry point is allowed, found 'BrokenEntries.NoDefaultCtorApp'",
                "ZPSP007: Multiple classes are annotated with [PspEntryPoint]; only one application entry point is allowed, found 'BrokenEntries.NotAPspApp'",
                "ZPSP007: Multiple classes are annotated with [PspEntryPoint]; only one application entry point is allowed, found 'BrokenEntries.OuterContainer.NestedApp'",
                "ZPSP007: Multiple classes are annotated with [PspEntryPoint]; only one application entry point is allowed, found 'BrokenEntries.StaticApp'");
            invalidResult.GeneratedTrees.Should().BeEmpty();

            string singleStaticSource = """
                using ZeroPsp.Sys;

                namespace StaticCheck
                {
                    [PspEntryPoint]
                    public static class SingleStaticApp
                    {
                    }
                }
                """;

            GeneratorDriverRunResult staticResult = RunGenerator(singleStaticSource, OutputKind.DynamicallyLinkedLibrary, allowUnsafe: false, out _);
            staticResult.Diagnostics.Select(static d => $"{d.Id}: {d.GetMessage()}").Should().Equal(
                "ZPSP006: Class 'StaticCheck.SingleStaticApp' annotated with [PspEntryPoint] must not be static");
            staticResult.GeneratedTrees.Should().BeEmpty();

            string multipleSource = """
                using ZeroPsp.Core;
                using ZeroPsp.Sys;

                namespace NsA
                {
                    [PspEntryPoint]
                    public sealed class App : PspApp
                    {
                        protected override void OnFrame(PspFrameContext frame)
                        {
                        }
                    }
                }

                namespace NsB
                {
                    [PspEntryPoint]
                    public sealed class App : PspApp
                    {
                        protected override void OnFrame(PspFrameContext frame)
                        {
                        }
                    }
                }
                """;

            GeneratorDriverRunResult multiResult = RunGenerator(multipleSource, OutputKind.DynamicallyLinkedLibrary, allowUnsafe: false, out _);
            multiResult.Diagnostics.Select(static d => $"{d.Id}: {d.GetMessage()}").Should().Equal(
                "ZPSP007: Multiple classes are annotated with [PspEntryPoint]; only one application entry point is allowed, found 'NsB.App'");
            multiResult.GeneratedTrees.Should().BeEmpty();
        }

        [Fact]
        public void EntryPoint_ValidPspApp_GeneratesSafeMainAndProgramMainCompilingWithoutUnsafe()
        {
            string source = """
                using ZeroPsp.Core;
                using ZeroPsp.Sys;

                [assembly: PspModule("SafeEntrySample", Attributes = 0, Major = 1, Minor = 0)]

                namespace SafeAppDemo
                {
                    [PspEntryPoint]
                    public sealed class MyGameApp : PspApp
                    {
                        protected override void OnFrame(PspFrameContext frame)
                        {
                            if (GamePad.WasPressed(PspCtrlButtons.Start))
                            {
                                RequestExit();
                            }
                        }
                    }
                }
                """;

            GeneratorDriverRunResult runResult = RunGenerator(source, OutputKind.ConsoleApplication, allowUnsafe: false, out Compilation outputCompilation);

            runResult.Diagnostics.Should().BeEmpty();
            outputCompilation.GetDiagnostics().Where(static d => d.Severity is DiagnosticSeverity.Error or DiagnosticSeverity.Warning).Should().BeEmpty();

            runResult.GeneratedTrees.Select(static t => System.IO.Path.GetFileName(t.FilePath)).Should().Equal(
                "ZeroPspGeneratedModuleInfo.g.cs",
                "ZeroPspGeneratedEntryPoint.g.cs",
                "ZeroPspGeneratedStubs.g.cs");

            string generatedEntryText = NormalizeLineEndings(runResult.GeneratedTrees[1].GetText().ToString());
            string expectedEntryText =
                "// <auto-generated/>\n" +
                "#nullable enable\n\n" +
                "namespace ZeroPsp.Generated\n" +
                "{\n" +
                "    internal static class ZeroPspGeneratedEntryPoint\n" +
                "    {\n" +
                "        #region Public Methods\n\n" +
                "        public static void Main()\n" +
                "        {\n" +
                "            using (global::SafeAppDemo.MyGameApp app = new global::SafeAppDemo.MyGameApp())\n" +
                "            {\n" +
                "                app.Run();\n" +
                "            }\n" +
                "        }\n\n" +
                "        [global::System.Runtime.InteropServices.UnmanagedCallersOnly(\n" +
                "            CallConvs = [typeof(global::System.Runtime.CompilerServices.CallConvCdecl)],\n" +
                "            EntryPoint = \"Program_Main\")]\n" +
                "        public static void Program_Main()\n" +
                "        {\n" +
                "            Main();\n" +
                "        }\n\n" +
                "        #endregion\n" +
                "    }\n" +
                "}\n";

            generatedEntryText.Should().Be(expectedEntryText);
        }

        [Fact]
        public void ImplicitlyPrivateAndExtensionImports_GenerateMatchingPartialImplementations()
        {
            string source = """
                using ZeroPsp.Sys;

                namespace ModifierTest
                {
                    [PspLibrary("LoadExecForUser")]
                    public static partial class ExitLib
                    {
                        [PspImport(0x05572A5Fu)]
                        static partial void sceKernelExitGame();

                        [PspImport(0x4AC57943u)]
                        public static partial int sceKernelRegisterExitCallback(this int callbackId);

                        public static void Exit()
                        {
                            sceKernelExitGame();
                        }
                    }
                }
                """;

            GeneratorDriverRunResult runResult = RunGenerator(source, out Compilation outputCompilation);

            runResult.Diagnostics.Should().BeEmpty();
            outputCompilation.GetDiagnostics().Where(static d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();

            SyntaxTree bindingsTree = runResult.GeneratedTrees.Single(static t => System.IO.Path.GetFileName(t.FilePath) == "ModifierTest.ExitLib.PspImports.g.cs");

            string expectedFile =
                "// <auto-generated/>\n" +
                "#nullable enable\n\n" +
                "namespace ModifierTest\n" +
                "{\n" +
                "    public static partial class ExitLib\n" +
                "    {\n" +
                "        [global::System.Runtime.InteropServices.DllImport(\"*\", EntryPoint = \"sceKernelExitGame\")]\n" +
                "        private static extern void __PspExtern_sceKernelExitGame();\n\n" +
                "        static partial void sceKernelExitGame()\n" +
                "        {\n" +
                "            __PspExtern_sceKernelExitGame();\n" +
                "        }\n\n" +
                "        [global::System.Runtime.InteropServices.DllImport(\"*\", EntryPoint = \"sceKernelRegisterExitCallback\")]\n" +
                "        private static extern int __PspExtern_sceKernelRegisterExitCallback(int callbackId);\n\n" +
                "        public static partial int sceKernelRegisterExitCallback(this int callbackId)\n" +
                "        {\n" +
                "            return __PspExtern_sceKernelRegisterExitCallback(callbackId);\n" +
                "        }\n" +
                "    }\n" +
                "}\n";

            NormalizeLineEndings(bindingsTree.GetText().ToString()).Should().Be(expectedFile);
        }

        [Fact]
        public void ImportSignatureDiagnostics_RejectMissingNidFloatArgumentExcessSlotsAndRegisterLikeEntryPoint()
        {
            string source = """
                using ZeroPsp.Sys;

                namespace SignatureTest
                {
                    [PspLibrary("sceFont")]
                    public static partial class FontLib
                    {
                        [PspImport]
                        public static partial int MissingNid();

                        [PspImport(EntryPoint = "namedOnly")]
                        public static partial int MissingNidWithEntryPoint();

                        [PspImport(0x00000001u)]
                        public static partial int FloatArgument(uint handle, float resolution);

                        [PspImport(0x00000002u)]
                        public static partial int NineSlots(int a, int b, int c, int d, int e, int f, int g, int h, int i);

                        [PspImport(0x00000003u)]
                        public static partial int PaddedNineSlots(int a, long b, long c, long d, int e);

                        [PspImport(0x00000004u, EntryPoint = "$register")]
                        public static partial int DollarEntryPoint();

                        [PspImport(0x00000005u)]
                        public static partial int FloatByReference(ref float value);
                    }
                }
                """;

            GeneratorDriverRunResult runResult = RunGenerator(source, out _);

            (string Id, DiagnosticSeverity Severity, string Message)[] actualDiagnostics = runResult.Diagnostics
                .OrderBy(static d => d.Id, StringComparer.Ordinal)
                .ThenBy(static d => d.GetMessage(), StringComparer.Ordinal)
                .Select(static d => (d.Id, d.Severity, d.GetMessage()))
                .ToArray();

            actualDiagnostics.Should().Equal(
                ("ZPSP004", DiagnosticSeverity.Error, "Invalid [PspImport] on method 'DollarEntryPoint': entry point '$register' is not a valid MIPS assembly symbol"),
                ("ZPSP004", DiagnosticSeverity.Error, "Invalid [PspImport] on method 'FloatArgument': parameter 'resolution' is a float; PSP system calls take float arguments in FPU registers, which import stubs cannot marshal"),
                ("ZPSP004", DiagnosticSeverity.Error, "Invalid [PspImport] on method 'MissingNid': no NID was specified; pass it as the constructor argument or the Nid property"),
                ("ZPSP004", DiagnosticSeverity.Error, "Invalid [PspImport] on method 'MissingNidWithEntryPoint': no NID was specified; pass it as the constructor argument or the Nid property"),
                ("ZPSP004", DiagnosticSeverity.Error, "Invalid [PspImport] on method 'NineSlots': signature needs 9 argument register slots but PSP system calls accept at most 8"),
                ("ZPSP004", DiagnosticSeverity.Error, "Invalid [PspImport] on method 'PaddedNineSlots': signature needs 9 argument register slots but PSP system calls accept at most 8"));

            SyntaxTree stubsTree = runResult.GeneratedTrees.Single(static t => System.IO.Path.GetFileName(t.FilePath) == "ZeroPspGeneratedStubs.g.cs");

            string[] nidLines = NormalizeLineEndings(stubsTree.GetText().ToString())
                .Split('\n')
                .Where(static line => line.StartsWith("    .word 0x", StringComparison.Ordinal))
                .ToArray();

            nidLines.Should().Equal("    .word 0x00000005");
        }

        [Fact]
        public void IncrementalPipeline_UnchangedOrTriviaEdit_ReusesCachedOutputs()
        {
            string source = """
                using ZeroPsp.Sys;

                [assembly: PspModule("CacheDemo")]

                namespace CacheDemo
                {
                    [PspLibrary("sceCacheDemo")]
                    public static partial class CacheDemoLib
                    {
                        [PspImport(Nid = 0x11223344u)]
                        public static partial int CacheDemoPing();
                    }
                }
                """;

            SyntaxTree tree1 = CSharpSyntaxTree.ParseText(source);
            CSharpCompilation comp1 = CreateCompilation([tree1]);
            PspSdkGenerator generator = new();
            GeneratorDriver driver1 = CSharpGeneratorDriver.Create(
                generators: [generator.AsSourceGenerator()],
                driverOptions: new GeneratorDriverOptions(default, trackIncrementalGeneratorSteps: true));

            driver1 = driver1.RunGenerators(comp1);
            GeneratorDriverRunResult result1 = driver1.GetRunResult();
            result1.Diagnostics.Should().BeEmpty();

            SyntaxTree tree2 = CSharpSyntaxTree.ParseText("namespace Unrelated { public static class Helper { public static int X() => 1; } }");
            CSharpCompilation comp2 = comp1.AddSyntaxTrees(tree2);

            GeneratorDriver driver2 = driver1.RunGenerators(comp2);
            GeneratorDriverRunResult result2 = driver2.GetRunResult();

            result2.Results[0].TrackedOutputSteps
                .SelectMany(static kv => kv.Value)
                .SelectMany(static s => s.Outputs)
                .Select(static o => o.Reason)
                .Should().AllBeEquivalentTo(IncrementalStepRunReason.Cached);
        }

        [Fact]
        public void KeywordParametersAndMultiClassLibraryGrouping_EmitsValidSingleLibraryLabelAndEscapedIdentifiers()
        {
            string source = """
                using ZeroPsp.Sys;

                namespace GroupedDemo
                {
                    [PspLibrary("sceDemo", Flags = 0x4001)]
                    public static partial class DemoPartA
                    {
                    }

                    public static unsafe partial class DemoPartA
                    {
                        [PspImport(Nid = 0x10000001u)]
                        public static partial int SendEvent(int @event, void* @params);
                    }

                    [PspLibrary("sceDemo", Flags = 0x4001)]
                    public static partial class DemoPartB
                    {
                        [PspImport(Nid = 0x10000002u)]
                        public static partial void FinishDemo();
                    }
                }
                """;

            GeneratorDriverRunResult runResult = RunGenerator(source, out Compilation outputCompilation);

            runResult.Diagnostics.Should().BeEmpty();
            outputCompilation.GetDiagnostics().Where(static d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();

            string partASource = NormalizeLineEndings(runResult.GeneratedTrees[0].GetText().ToString());
            string expectedPartA =
                "// <auto-generated/>\n" +
                "#nullable enable\n\n" +
                "namespace GroupedDemo\n" +
                "{\n" +
                "    public static unsafe partial class DemoPartA\n" +
                "    {\n" +
                "        [global::System.Runtime.InteropServices.DllImport(\"*\", EntryPoint = \"SendEvent\")]\n" +
                "        private static extern int __PspExtern_SendEvent(int @event, void* @params);\n\n" +
                "        public static partial int SendEvent(int @event, void* @params)\n" +
                "        {\n" +
                "            return __PspExtern_SendEvent(@event, @params);\n" +
                "        }\n" +
                "    }\n" +
                "}\n";

            partASource.Should().Be(expectedPartA);

            string stubsSource = NormalizeLineEndings(runResult.GeneratedTrees[2].GetText().ToString());
            int libLabelOccurrences = stubsSource.Split("__lib_name_sceDemo:").Length - 1;
            libLabelOccurrences.Should().Be(1);
        }

        [Fact]
        public void LibraryAndImports_GeneratesExactPartialBindingsAndStubsAssembly()
        {
            string source = """
                using ZeroPsp.Sys;

                namespace DemoApp
                {
                    [PspLibrary("sceDisplay", Flags = 0x4001, Version = 0x0011)]
                    public static unsafe partial class DisplayImports
                    {
                        [PspImport(Nid = 0x289D82FEu)]
                        public static partial int sceDisplaySetFrameBuf(void* topAddr, int bufferWidth, int pixelFormat, int sync);

                        [PspImport(0x984C27E7u)]
                        public static partial int sceDisplayWaitVblankStart();
                    }

                    [PspLibrary("LoadExecForUser", Flags = 0x4001)]
                    public static partial class KernelExit
                    {
                        [PspImport(Nid = 0x05572A5Fu, EntryPoint = "sceKernelExitGame")]
                        [System.Runtime.InteropServices.DllImport("*", EntryPoint = "sceKernelExitGame")]
                        public static extern void ExitGame();
                    }
                }
                """;

            GeneratorDriverRunResult runResult = RunGenerator(source, out Compilation outputCompilation);

            runResult.Diagnostics.Should().BeEmpty();
            outputCompilation.GetDiagnostics().Where(static d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();

            runResult.GeneratedTrees.Select(static t => System.IO.Path.GetFileName(t.FilePath)).Should().Equal(
                "DemoApp.DisplayImports.PspImports.g.cs",
                "ZeroPspGeneratedStubs.g.cs");

            string partialSource = runResult.GeneratedTrees[0].GetText().ToString();
            string expectedPartialSource =
                "// <auto-generated/>\n" +
                "#nullable enable\n\n" +
                "namespace DemoApp\n" +
                "{\n" +
                "    public static unsafe partial class DisplayImports\n" +
                "    {\n" +
                "        [global::System.Runtime.InteropServices.DllImport(\"*\", EntryPoint = \"sceDisplaySetFrameBuf\")]\n" +
                "        private static extern int __PspExtern_sceDisplaySetFrameBuf(void* topAddr, int bufferWidth, int pixelFormat, int sync);\n\n" +
                "        public static partial int sceDisplaySetFrameBuf(void* topAddr, int bufferWidth, int pixelFormat, int sync)\n" +
                "        {\n" +
                "            return __PspExtern_sceDisplaySetFrameBuf(topAddr, bufferWidth, pixelFormat, sync);\n" +
                "        }\n\n" +
                "        [global::System.Runtime.InteropServices.DllImport(\"*\", EntryPoint = \"sceDisplayWaitVblankStart\")]\n" +
                "        private static extern int __PspExtern_sceDisplayWaitVblankStart();\n\n" +
                "        public static partial int sceDisplayWaitVblankStart()\n" +
                "        {\n" +
                "            return __PspExtern_sceDisplayWaitVblankStart();\n" +
                "        }\n" +
                "    }\n" +
                "}\n";

            NormalizeLineEndings(partialSource).Should().Be(expectedPartialSource);

            string stubsFileText = runResult.GeneratedTrees[1].GetText().ToString();
            string expectedStubsAsm =
                "    .set noreorder\n\n" +
                "    .section .rodata.sceResident.LoadExecForUser,\"a\",@progbits\n" +
                "__lib_name_LoadExecForUser:\n" +
                "    .asciz \"LoadExecForUser\"\n\n" +
                "    .section .sceStub.text.LoadExecForUser.sceKernelExitGame,\"ax\",@progbits\n" +
                "    .p2align 2\n" +
                "    .globl sceKernelExitGame\n" +
                "    .type sceKernelExitGame, @function\n" +
                "    .reloc ., R_MIPS_NONE, __stub_LoadExecForUser_sceKernelExitGame\n" +
                "sceKernelExitGame:\n" +
                "    jr $ra\n" +
                "    nop\n\n" +
                "    .section .rodata.sceNid.LoadExecForUser.sceKernelExitGame,\"a\",@progbits\n" +
                "    .p2align 2\n" +
                "__nid_LoadExecForUser_sceKernelExitGame:\n" +
                "    .word 0x05572A5F\n\n" +
                "    .section .lib.stub.LoadExecForUser.sceKernelExitGame,\"a\",@progbits\n" +
                "    .p2align 2\n" +
                "__stub_LoadExecForUser_sceKernelExitGame:\n" +
                "    .word __lib_name_LoadExecForUser\n" +
                "    .hword 0x0000\n" +
                "    .hword 0x4001\n" +
                "    .byte 5\n" +
                "    .byte 0\n" +
                "    .hword 1\n" +
                "    .word __nid_LoadExecForUser_sceKernelExitGame\n" +
                "    .word sceKernelExitGame\n\n" +
                "    .section .rodata.sceResident.sceDisplay,\"a\",@progbits\n" +
                "__lib_name_sceDisplay:\n" +
                "    .asciz \"sceDisplay\"\n\n" +
                "    .section .sceStub.text.sceDisplay.sceDisplaySetFrameBuf,\"ax\",@progbits\n" +
                "    .p2align 2\n" +
                "    .globl sceDisplaySetFrameBuf\n" +
                "    .type sceDisplaySetFrameBuf, @function\n" +
                "    .reloc ., R_MIPS_NONE, __stub_sceDisplay_sceDisplaySetFrameBuf\n" +
                "sceDisplaySetFrameBuf:\n" +
                "    jr $ra\n" +
                "    nop\n\n" +
                "    .section .rodata.sceNid.sceDisplay.sceDisplaySetFrameBuf,\"a\",@progbits\n" +
                "    .p2align 2\n" +
                "__nid_sceDisplay_sceDisplaySetFrameBuf:\n" +
                "    .word 0x289D82FE\n\n" +
                "    .section .lib.stub.sceDisplay.sceDisplaySetFrameBuf,\"a\",@progbits\n" +
                "    .p2align 2\n" +
                "__stub_sceDisplay_sceDisplaySetFrameBuf:\n" +
                "    .word __lib_name_sceDisplay\n" +
                "    .hword 0x0011\n" +
                "    .hword 0x4001\n" +
                "    .byte 5\n" +
                "    .byte 0\n" +
                "    .hword 1\n" +
                "    .word __nid_sceDisplay_sceDisplaySetFrameBuf\n" +
                "    .word sceDisplaySetFrameBuf\n\n" +
                "    .section .sceStub.text.sceDisplay.sceDisplayWaitVblankStart,\"ax\",@progbits\n" +
                "    .p2align 2\n" +
                "    .globl sceDisplayWaitVblankStart\n" +
                "    .type sceDisplayWaitVblankStart, @function\n" +
                "    .reloc ., R_MIPS_NONE, __stub_sceDisplay_sceDisplayWaitVblankStart\n" +
                "sceDisplayWaitVblankStart:\n" +
                "    jr $ra\n" +
                "    nop\n\n" +
                "    .section .rodata.sceNid.sceDisplay.sceDisplayWaitVblankStart,\"a\",@progbits\n" +
                "    .p2align 2\n" +
                "__nid_sceDisplay_sceDisplayWaitVblankStart:\n" +
                "    .word 0x984C27E7\n\n" +
                "    .section .lib.stub.sceDisplay.sceDisplayWaitVblankStart,\"a\",@progbits\n" +
                "    .p2align 2\n" +
                "__stub_sceDisplay_sceDisplayWaitVblankStart:\n" +
                "    .word __lib_name_sceDisplay\n" +
                "    .hword 0x0011\n" +
                "    .hword 0x4001\n" +
                "    .byte 5\n" +
                "    .byte 0\n" +
                "    .hword 1\n" +
                "    .word __nid_sceDisplay_sceDisplayWaitVblankStart\n" +
                "    .word sceDisplayWaitVblankStart\n";

            string expectedStubsFile =
                "// <auto-generated/>\n" +
                "#nullable enable\n\n" +
                "namespace ZeroPsp.Generated\n" +
                "{\n" +
                "    internal static class ZeroPspGeneratedStubs\n" +
                "    {\n" +
                "        #region Fields\n\n" +
                "        public const string StubsAssembly = @\"" + expectedStubsAsm.Replace("\"", "\"\"") + "\";\n\n" +
                "        #endregion\n" +
                "    }\n" +
                "}\n";

            NormalizeLineEndings(stubsFileText).Should().Be(expectedStubsFile);
        }

        [Fact]
        public void LongEnumArgument_OccupiesAlignedRegisterPairAndGetsStackTrampoline()
        {
            string source = """
                using ZeroPsp.Sys;

                namespace LongEnumTest
                {
                    public enum SeekOffset : long
                    {
                        Start = 0
                    }

                    [PspLibrary("IoFileMgrForUser")]
                    public static partial class IoTest
                    {
                        [PspImport(0x27EB27B8u)]
                        public static partial long sceIoLseek(int fd, SeekOffset offset, int whence);
                    }
                }
                """;

            GeneratorDriverRunResult runResult = RunGenerator(source, out Compilation outputCompilation);

            runResult.Diagnostics.Should().BeEmpty();
            outputCompilation.GetDiagnostics().Where(static d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();

            SyntaxTree stubsTree = runResult.GeneratedTrees.Single(static t => System.IO.Path.GetFileName(t.FilePath) == "ZeroPspGeneratedStubs.g.cs");

            string expectedStubsAsm =
                "    .set noreorder\n\n" +
                "    .section .rodata.sceResident.IoFileMgrForUser,\"a\",@progbits\n" +
                "__lib_name_IoFileMgrForUser:\n" +
                "    .asciz \"IoFileMgrForUser\"\n\n" +
                "    .section .sceStub.text.IoFileMgrForUser.sceIoLseek,\"ax\",@progbits\n" +
                "    .p2align 2\n" +
                "    .type __psp_stub_sceIoLseek, @function\n" +
                "    .reloc ., R_MIPS_NONE, __stub_IoFileMgrForUser_sceIoLseek\n" +
                "__psp_stub_sceIoLseek:\n" +
                "    jr $ra\n" +
                "    nop\n\n" +
                "    .section .text.pspTrampoline.IoFileMgrForUser.sceIoLseek,\"ax\",@progbits\n" +
                "    .p2align 2\n" +
                "    .globl sceIoLseek\n" +
                "    .type sceIoLseek, @function\n" +
                "sceIoLseek:\n" +
                "    lw $t0, 16($sp)\n" +
                "    j __psp_stub_sceIoLseek\n" +
                "    nop\n\n" +
                "    .section .rodata.sceNid.IoFileMgrForUser.sceIoLseek,\"a\",@progbits\n" +
                "    .p2align 2\n" +
                "__nid_IoFileMgrForUser_sceIoLseek:\n" +
                "    .word 0x27EB27B8\n\n" +
                "    .section .lib.stub.IoFileMgrForUser.sceIoLseek,\"a\",@progbits\n" +
                "    .p2align 2\n" +
                "__stub_IoFileMgrForUser_sceIoLseek:\n" +
                "    .word __lib_name_IoFileMgrForUser\n" +
                "    .hword 0x0000\n" +
                "    .hword 0x4001\n" +
                "    .byte 5\n" +
                "    .byte 0\n" +
                "    .hword 1\n" +
                "    .word __nid_IoFileMgrForUser_sceIoLseek\n" +
                "    .word __psp_stub_sceIoLseek\n";

            string expectedFile =
                "// <auto-generated/>\n" +
                "#nullable enable\n\n" +
                "namespace ZeroPsp.Generated\n" +
                "{\n" +
                "    internal static class ZeroPspGeneratedStubs\n" +
                "    {\n" +
                "        #region Fields\n\n" +
                "        public const string StubsAssembly = @\"" + expectedStubsAsm.Replace("\"", "\"\"") + "\";\n\n" +
                "        #endregion\n" +
                "    }\n" +
                "}\n";

            NormalizeLineEndings(stubsTree.GetText().ToString()).Should().Be(expectedFile);
        }

        [Fact]
        public void ModuleAttribute_GeneratesExactModuleInfoSourceAndCompilesCleanly()
        {
            string source = """
                using ZeroPsp.Sys;

                [assembly: PspModule("HelloZero", Attributes = 0x1000, Major = 2, Minor = 3)]
                """;

            GeneratorDriverRunResult runResult = RunGenerator(source, out Compilation outputCompilation);

            runResult.Diagnostics.Should().BeEmpty();
            outputCompilation.GetDiagnostics().Where(static d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
            runResult.GeneratedTrees.Length.Should().Be(2);

            SyntaxTree generatedTree = runResult.GeneratedTrees[0];
            System.IO.Path.GetFileName(generatedTree.FilePath).Should().Be("ZeroPspGeneratedModuleInfo.g.cs");
            System.IO.Path.GetFileName(runResult.GeneratedTrees[1].FilePath).Should().Be("ZeroPspGeneratedStubs.g.cs");

            string expectedModuleAsm =
                "    .set noreorder\n\n" +
                "    .section .rodata.sceModuleInfo, \"a\", @progbits\n" +
                "    .p2align 2\n" +
                "    .globl module_info\n" +
                "module_info:\n" +
                "    .hword 0x1000\n" +
                "    .byte 0x03\n" +
                "    .byte 0x02\n" +
                "    .ascii \"HelloZero\"\n" +
                "    .space 19, 0\n" +
                "    .word _gp\n" +
                "    .word __lib_ent_top\n" +
                "    .word __lib_ent_bottom\n" +
                "    .word __lib_stub_top\n" +
                "    .word __lib_stub_bottom\n\n" +
                "    .section .rodata.sceResident, \"a\", @progbits\n" +
                "    .p2align 2\n" +
                "__syslib_nid_table:\n" +
                "    .word 0xD632ACDB\n" +
                "    .word 0xF01D73A7\n" +
                "    .word _start\n" +
                "    .word module_info\n\n" +
                "    .section .lib.ent, \"a\", @progbits\n" +
                "    .p2align 2\n" +
                "__syslib_ent:\n" +
                "    .word 0\n" +
                "    .hword 0x0000\n" +
                "    .hword 0x8000\n" +
                "    .byte 4\n" +
                "    .byte 1\n" +
                "    .hword 1\n" +
                "    .word __syslib_nid_table\n";

            string expectedFile =
                "// <auto-generated/>\n" +
                "#nullable enable\n\n" +
                "namespace ZeroPsp.Generated\n" +
                "{\n" +
                "    internal static class ZeroPspGeneratedModuleInfo\n" +
                "    {\n" +
                "        #region Fields\n\n" +
                "        public const string ModuleInfoAssembly = @\"" + expectedModuleAsm.Replace("\"", "\"\"") + "\";\n\n" +
                "        #endregion\n" +
                "    }\n" +
                "}\n";

            NormalizeLineEndings(generatedTree.GetText().ToString()).Should().Be(expectedFile);
        }

        [Fact]
        public void SixArgImport_EmitsExactO32ToPspEabiTrampoline()
        {
            string source = """
                using ZeroPsp.Sys;

                namespace SixArgTest
                {
                    [PspLibrary("ThreadManForUser", Version = 0x0000, Flags = 0x4001)]
                    public static unsafe partial class ThreadTest
                    {
                        [PspImport(0x446D8DE6u)]
                        public static partial int sceKernelCreateThread(byte* name, void* entry, int priority, int stackSize, uint attr, void* option);
                    }
                }
                """;

            GeneratorDriverRunResult runResult = RunGenerator(source, out Compilation outputCompilation);

            runResult.Diagnostics.Should().BeEmpty();
            outputCompilation.GetDiagnostics().Where(static d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();

            SyntaxTree stubsTree = runResult.GeneratedTrees.Single(static t => System.IO.Path.GetFileName(t.FilePath) == "ZeroPspGeneratedStubs.g.cs");

            string expectedStubsAsm =
                "    .set noreorder\n\n" +
                "    .section .rodata.sceResident.ThreadManForUser,\"a\",@progbits\n" +
                "__lib_name_ThreadManForUser:\n" +
                "    .asciz \"ThreadManForUser\"\n\n" +
                "    .section .sceStub.text.ThreadManForUser.sceKernelCreateThread,\"ax\",@progbits\n" +
                "    .p2align 2\n" +
                "    .type __psp_stub_sceKernelCreateThread, @function\n" +
                "    .reloc ., R_MIPS_NONE, __stub_ThreadManForUser_sceKernelCreateThread\n" +
                "__psp_stub_sceKernelCreateThread:\n" +
                "    jr $ra\n" +
                "    nop\n\n" +
                "    .section .text.pspTrampoline.ThreadManForUser.sceKernelCreateThread,\"ax\",@progbits\n" +
                "    .p2align 2\n" +
                "    .globl sceKernelCreateThread\n" +
                "    .type sceKernelCreateThread, @function\n" +
                "sceKernelCreateThread:\n" +
                "    lw $t0, 16($sp)\n" +
                "    lw $t1, 20($sp)\n" +
                "    j __psp_stub_sceKernelCreateThread\n" +
                "    nop\n\n" +
                "    .section .rodata.sceNid.ThreadManForUser.sceKernelCreateThread,\"a\",@progbits\n" +
                "    .p2align 2\n" +
                "__nid_ThreadManForUser_sceKernelCreateThread:\n" +
                "    .word 0x446D8DE6\n\n" +
                "    .section .lib.stub.ThreadManForUser.sceKernelCreateThread,\"a\",@progbits\n" +
                "    .p2align 2\n" +
                "__stub_ThreadManForUser_sceKernelCreateThread:\n" +
                "    .word __lib_name_ThreadManForUser\n" +
                "    .hword 0x0000\n" +
                "    .hword 0x4001\n" +
                "    .byte 5\n" +
                "    .byte 0\n" +
                "    .hword 1\n" +
                "    .word __nid_ThreadManForUser_sceKernelCreateThread\n" +
                "    .word __psp_stub_sceKernelCreateThread\n";

            string expectedFile =
                "// <auto-generated/>\n" +
                "#nullable enable\n\n" +
                "namespace ZeroPsp.Generated\n" +
                "{\n" +
                "    internal static class ZeroPspGeneratedStubs\n" +
                "    {\n" +
                "        #region Fields\n\n" +
                "        public const string StubsAssembly = @\"" + expectedStubsAsm.Replace("\"", "\"\"") + "\";\n\n" +
                "        #endregion\n" +
                "    }\n" +
                "}\n";

            NormalizeLineEndings(stubsTree.GetText().ToString()).Should().Be(expectedFile);
        }

        [Fact]
        public void SourceRebindingOfReferencedImports_SharesIdenticalStubAndAddsAliasWithoutDiagnostics()
        {
            string source = """
                using ZeroPsp.Sys;

                [assembly: PspModule("RebindApp")]

                namespace RebindApp
                {
                    [PspLibrary("sceDisplay")]
                    public static partial class MyDisplay
                    {
                        [PspImport(0x984C27E7u)]
                        public static partial int sceDisplayWaitVblankStart();

                        [PspImport(0x0E20F177u, EntryPoint = "myDisplaySetMode")]
                        public static partial int SetMode(int mode, int width, int height);
                    }
                }
                """;

            GeneratorDriverRunResult runResult = RunGenerator(source, out Compilation outputCompilation);

            runResult.Diagnostics.Should().BeEmpty();
            outputCompilation.GetDiagnostics().Where(static d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();

            SyntaxTree stubsTree = runResult.GeneratedTrees.Single(static t => System.IO.Path.GetFileName(t.FilePath) == "ZeroPspGeneratedStubs.g.cs");
            string[] stubLines = NormalizeLineEndings(stubsTree.GetText().ToString()).Split('\n');

            stubLines.Where(static line => line is "    .word 0x984C27E7" or "    .word 0x0E20F177").Should().Equal(
                "    .word 0x0E20F177",
                "    .word 0x0E20F177",
                "    .word 0x984C27E7");

            stubLines.Where(static line => line is "myDisplaySetMode:" or "sceDisplaySetMode:" or "sceDisplayWaitVblankStart:").Should().Equal(
                "myDisplaySetMode:",
                "sceDisplaySetMode:",
                "sceDisplayWaitVblankStart:");
        }

        [Fact]
        public void SourceRebindingWithDifferentArgumentLayout_ReportsZpsp004ForSourceMethod()
        {
            string source = """
                using ZeroPsp.Sys;

                [assembly: PspModule("RebindApp")]

                namespace RebindApp
                {
                    [PspLibrary("sceDisplay")]
                    public static partial class MyDisplay
                    {
                        [PspImport(0x0E20F177u)]
                        public static partial int sceDisplaySetMode(int mode, int width, int height, int a, int b, int c);
                    }
                }
                """;

            GeneratorDriverRunResult runResult = RunGenerator(source, out _);

            runResult.Diagnostics.Select(static d => (d.Id, d.Severity, d.GetMessage(), d.Location.GetLineSpan().StartLinePosition.Line)).Should().Equal(
                ("ZPSP004", DiagnosticSeverity.Error, "Invalid [PspImport] on method 'sceDisplaySetMode': native entry point symbol 'sceDisplaySetMode' is also bound by a referenced assembly with a different argument layout", 10));
        }

        #endregion

        #region Private Methods

        private static CSharpCompilation CreateCompilation(
            SyntaxTree[] syntaxTrees,
            OutputKind outputKind = OutputKind.DynamicallyLinkedLibrary,
            bool allowUnsafe = true)
        {
            List<MetadataReference> references =
            [
                MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
                MetadataReference.CreateFromFile(typeof(DllImportAttribute).Assembly.Location),
                MetadataReference.CreateFromFile(typeof(PspApp).Assembly.Location),
                MetadataReference.CreateFromFile(typeof(GuContext).Assembly.Location),
                MetadataReference.CreateFromFile(typeof(PspModuleAttribute).Assembly.Location)
            ];

            string? runtimeDir = System.IO.Path.GetDirectoryName(typeof(object).Assembly.Location);

            if (!string.IsNullOrWhiteSpace(runtimeDir))
            {
                string systemRuntimePath = System.IO.Path.Combine(runtimeDir, "System.Runtime.dll");

                if (System.IO.File.Exists(systemRuntimePath))
                {
                    references.Add(MetadataReference.CreateFromFile(systemRuntimePath));
                }
            }

            return CSharpCompilation.Create(
                assemblyName: "ZeroPspGeneratorTestAssembly",
                syntaxTrees: syntaxTrees,
                references: references,
                options: new CSharpCompilationOptions(outputKind, allowUnsafe: allowUnsafe));
        }

        private static string NormalizeLineEndings(string text)
        {
            return text.Replace("\r\n", "\n");
        }

        private static GeneratorDriverRunResult RunGenerator(string source, out Compilation outputCompilation)
        {
            return RunGenerator(source, OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true, out outputCompilation);
        }

        private static GeneratorDriverRunResult RunGenerator(
            string source,
            OutputKind outputKind,
            bool allowUnsafe,
            out Compilation outputCompilation)
        {
            SyntaxTree syntaxTree = CSharpSyntaxTree.ParseText(source);
            CSharpCompilation compilation = CreateCompilation([syntaxTree], outputKind, allowUnsafe);

            PspSdkGenerator generator = new();
            GeneratorDriver driver = CSharpGeneratorDriver.Create(generator);
            driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out outputCompilation, out _);

            return driver.GetRunResult();
        }

        #endregion
    }
}
