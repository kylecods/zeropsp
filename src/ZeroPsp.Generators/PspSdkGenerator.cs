using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using System.Threading;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace ZeroPsp.Generators
{
    /// <summary>
    /// Roslyn incremental source generator that emits PlayStation Portable module metadata (<c>psp_module_info.s</c>),
    /// P/Invoke bindings, and per-NID MIPS32 syscall stubs (<c>psp_stubs.s</c>).
    /// </summary>
    /// <remarks>
    /// Recognizes <c>[assembly: PspModule(...)]</c>, <c>[PspLibrary(...)]</c>, and <c>[PspImport(...)]</c> from <c>ZeroPsp.Sys</c>,
    /// including <c>[PspLibrary]</c> declarations in referenced assemblies when compiling an application module.
    /// </remarks>
    [Generator(LanguageNames.CSharp)]
    public sealed class PspSdkGenerator : IIncrementalGenerator
    {
        #region Fields

        private const int MaxPspArgSlots = 8;
        private const string PspAppMetadataName = "ZeroPsp.Core.PspApp";
        private const string PspEntryPointMetadataName = "ZeroPsp.Sys.PspEntryPointAttribute";
        private const string PspImportMetadataName = "ZeroPsp.Sys.PspImportAttribute";
        private const string PspLibraryMetadataName = "ZeroPsp.Sys.PspLibraryAttribute";
        private const string PspModuleMetadataName = "ZeroPsp.Sys.PspModuleAttribute";
        private const string SysAssemblyName = "ZeroPsp.Sys";

        #endregion

        #region Public Methods

        /// <summary>
        /// Registers incremental generation pipelines for PSP module metadata and NID import stubs.
        /// </summary>
        /// <param name="context">The Roslyn incremental generator initialization context.</param>
        /// <remarks>
        /// Emits diagnostics <c>ZPSP001</c> through <c>ZPSP007</c> for module, library, import, and entry point declarations.
        /// </remarks>
        public void Initialize(IncrementalGeneratorInitializationContext context)
        {
            IncrementalValueProvider<ModuleParseResult?> moduleProvider = context.CompilationProvider.Select(
                static (compilation, cancellationToken) => ExtractModuleInfo(compilation, cancellationToken));

            context.RegisterSourceOutput(
                moduleProvider,
                static (productionContext, result) => EmitModuleOutput(productionContext, result));

            IncrementalValuesProvider<EntryPointParseResult?> entryPointProvider = context.SyntaxProvider.ForAttributeWithMetadataName(
                PspEntryPointMetadataName,
                predicate: static (node, _) => node is ClassDeclarationSyntax,
                transform: static (syntaxContext, cancellationToken) => ExtractEntryPointInfo(syntaxContext, cancellationToken));

            context.RegisterSourceOutput(
                entryPointProvider.Collect(),
                static (productionContext, candidates) => EmitEntryPointOutput(productionContext, candidates));

            IncrementalValueProvider<ReferencedLibrariesResult> referencedLibrariesProvider = context.CompilationProvider.Select(
                static (compilation, cancellationToken) => ExtractReferencedLibraries(compilation, cancellationToken));

            IncrementalValuesProvider<LibraryParseResult?> libraryProvider = context.SyntaxProvider.ForAttributeWithMetadataName(
                PspLibraryMetadataName,
                predicate: static (node, _) => node is ClassDeclarationSyntax,
                transform: static (syntaxContext, cancellationToken) => ExtractLibraryInfo(syntaxContext, cancellationToken));

            IncrementalValuesProvider<DiagnosticRecord?> orphanImportProvider = context.SyntaxProvider.ForAttributeWithMetadataName(
                PspImportMetadataName,
                predicate: static (node, _) => node is MethodDeclarationSyntax,
                transform: static (syntaxContext, cancellationToken) => CheckOrphanImport(syntaxContext, cancellationToken));

            IncrementalValueProvider<((ImmutableArray<LibraryParseResult?> Libraries, ImmutableArray<DiagnosticRecord?> Orphans) SourceData, ReferencedLibrariesResult ReferencedData)> combined =
                libraryProvider.Collect()
                    .Combine(orphanImportProvider.Collect())
                    .Combine(referencedLibrariesProvider);

            context.RegisterSourceOutput(
                combined,
                static (productionContext, data) => EmitLibrariesAndStubs(
                    productionContext,
                    data.SourceData.Libraries,
                    data.SourceData.Orphans,
                    data.ReferencedData));
        }

        #endregion

        #region Private Methods

        private static void AppendMethodImplementation(StringBuilder builder, ImportMethodModel method, string indent)
        {
            string accessibility = method.HasExplicitAccessibility ? FormatAccessibility(method.Accessibility) + " " : string.Empty;
            string unsafeModifier = method.IsUnsafe ? "unsafe " : string.Empty;
            string externName = "__PspExtern_" + method.MethodName;

            builder.Append(indent);
            builder.Append("[global::System.Runtime.InteropServices.DllImport(\"*\", EntryPoint = \"");
            builder.Append(EscapeCSharpString(method.EntryPoint));
            builder.AppendLine("\")]");

            builder.Append(indent);
            builder.Append("private static ");
            builder.Append(unsafeModifier);
            builder.Append("extern ");
            builder.Append(method.ReturnType);
            builder.Append(' ');
            builder.Append(externName);
            builder.Append('(');
            AppendParameterList(builder, method.Parameters, includeTypes: true, includeThisModifier: false);
            builder.AppendLine(");");
            builder.AppendLine();

            builder.Append(indent);
            builder.Append(accessibility);
            builder.Append("static ");
            builder.Append(unsafeModifier);
            builder.Append("partial ");
            builder.Append(method.ReturnType);
            builder.Append(' ');
            builder.Append(method.MethodName);
            builder.Append('(');
            AppendParameterList(builder, method.Parameters, includeTypes: true, includeThisModifier: true);
            builder.AppendLine(")");

            builder.Append(indent);
            builder.AppendLine("{");

            builder.Append(indent);
            builder.Append("    ");

            if (!method.ReturnsVoid)
            {
                builder.Append("return ");
            }

            builder.Append(externName);
            builder.Append('(');
            AppendParameterList(builder, method.Parameters, includeTypes: false, includeThisModifier: false);
            builder.AppendLine(");");

            builder.Append(indent);
            builder.AppendLine("}");
        }

        private static void AppendParameterList(
            StringBuilder builder,
            ImmutableArray<ImportParameterModel> parameters,
            bool includeTypes,
            bool includeThisModifier)
        {
            for (int i = 0; i < parameters.Length; i++)
            {
                if (i > 0)
                {
                    builder.Append(", ");
                }

                ImportParameterModel parameter = parameters[i];
                string escapedName = EscapeIdentifier(parameter.Name);

                if (includeTypes)
                {
                    string declPrefix = parameter.RefKind switch
                    {
                        RefKind.Ref => "ref ",
                        RefKind.Out => "out ",
                        RefKind.In => "in ",
                        RefKind.RefReadOnlyParameter => "ref readonly ",
                        _ => string.Empty
                    };

                    if (includeThisModifier && parameter.IsThis)
                    {
                        builder.Append("this ");
                    }

                    builder.Append(declPrefix);
                    builder.Append(parameter.TypeName);
                    builder.Append(' ');
                    builder.Append(escapedName);
                }
                else
                {
                    string callPrefix = parameter.RefKind switch
                    {
                        RefKind.Ref => "ref ",
                        RefKind.Out => "out ",
                        RefKind.In => "in ",
                        RefKind.RefReadOnlyParameter => "in ",
                        _ => string.Empty
                    };

                    builder.Append(callPrefix);
                    builder.Append(escapedName);
                }
            }
        }

        private static string BuildModuleInfoAssembly(ModuleModel module)
        {
            byte[] nameBytes = Encoding.ASCII.GetBytes(module.Name);
            int paddingBytes = 28 - nameBytes.Length;

            StringBuilder sb = new();
            sb.Append("    .set noreorder\n");
            sb.Append('\n');
            sb.Append("    .section .rodata.sceModuleInfo, \"a\", @progbits\n");
            sb.Append("    .p2align 2\n");
            sb.Append("    .globl module_info\n");
            sb.Append("module_info:\n");
            sb.Append("    .hword 0x").Append(module.Attributes.ToString("X4")).Append('\n');
            sb.Append("    .byte 0x").Append(module.Minor.ToString("X2")).Append('\n');
            sb.Append("    .byte 0x").Append(module.Major.ToString("X2")).Append('\n');
            sb.Append("    .ascii \"").Append(EscapeAssemblyString(module.Name)).Append("\"\n");
            sb.Append("    .space ").Append(paddingBytes).Append(", 0\n");
            sb.Append("    .word _gp\n");
            sb.Append("    .word __lib_ent_top\n");
            sb.Append("    .word __lib_ent_bottom\n");
            sb.Append("    .word __lib_stub_top\n");
            sb.Append("    .word __lib_stub_bottom\n");
            sb.Append('\n');
            sb.Append("    .section .rodata.sceResident, \"a\", @progbits\n");
            sb.Append("    .p2align 2\n");
            sb.Append("__syslib_nid_table:\n");
            sb.Append("    .word 0xD632ACDB\n");
            sb.Append("    .word 0xF01D73A7\n");
            sb.Append("    .word _start\n");
            sb.Append("    .word module_info\n");
            sb.Append('\n');
            sb.Append("    .section .lib.ent, \"a\", @progbits\n");
            sb.Append("    .p2align 2\n");
            sb.Append("__syslib_ent:\n");
            sb.Append("    .word 0\n");
            sb.Append("    .hword 0x0000\n");
            sb.Append("    .hword 0x8000\n");
            sb.Append("    .byte 4\n");
            sb.Append("    .byte 1\n");
            sb.Append("    .hword 1\n");
            sb.Append("    .word __syslib_nid_table\n");

            return sb.ToString();
        }

        private static string BuildPartialClassSource(LibraryModel library)
        {
            StringBuilder sb = new();
            sb.AppendLine("// <auto-generated/>");
            sb.AppendLine("#nullable enable");
            sb.AppendLine();

            bool hasNamespace = !string.IsNullOrWhiteSpace(library.NamespaceName);
            string indent = hasNamespace ? "        " : "    ";

            if (hasNamespace)
            {
                sb.Append("namespace ");
                sb.AppendLine(library.NamespaceName);
                sb.AppendLine("{");
            }

            string classIndent = hasNamespace ? "    " : string.Empty;
            string classAccessibility = FormatAccessibility(library.Accessibility);
            string staticModifier = library.IsStatic ? "static " : string.Empty;
            string unsafeModifier = library.IsClassUnsafe ? "unsafe " : string.Empty;

            sb.Append(classIndent);
            sb.Append(classAccessibility);
            sb.Append(' ');
            sb.Append(staticModifier);
            sb.Append(unsafeModifier);
            sb.Append("partial class ");
            sb.AppendLine(library.ClassName);

            sb.Append(classIndent);
            sb.AppendLine("{");

            ImmutableArray<ImportMethodModel> partialMethods = library.PartialMethods;

            for (int i = 0; i < partialMethods.Length; i++)
            {
                if (i > 0)
                {
                    sb.AppendLine();
                }

                AppendMethodImplementation(sb, partialMethods[i], indent);
            }

            sb.Append(classIndent);
            sb.AppendLine("}");

            if (hasNamespace)
            {
                sb.AppendLine("}");
            }

            return sb.ToString();
        }

        private static string BuildStubsAssembly(List<GroupedStubLibrary> groupedLibraries)
        {
            StringBuilder sb = new();
            sb.Append("    .set noreorder\n");

            for (int i = 0; i < groupedLibraries.Count; i++)
            {
                GroupedStubLibrary library = groupedLibraries[i];

                if (library.Stubs.Count == 0)
                {
                    continue;
                }

                string libSymbol = SanitizeAssemblyIdentifier(library.LibraryName);
                string libNameLabel = "__lib_name_" + libSymbol;

                sb.Append('\n');
                sb.Append("    .section .rodata.sceResident.").Append(libSymbol).Append(",\"a\",@progbits\n");
                sb.Append(libNameLabel).Append(":\n");
                sb.Append("    .asciz \"").Append(EscapeAssemblyString(library.LibraryName)).Append("\"\n");

                List<StubEntryModel> stubs = library.Stubs;

                for (int j = 0; j < stubs.Count; j++)
                {
                    StubEntryModel stub = stubs[j];
                    string funcSymbol = SanitizeAssemblyIdentifier(stub.EntryPoint);
                    string nidLabel = "__nid_" + libSymbol + "_" + funcSymbol;
                    string stubLabel = "__stub_" + libSymbol + "_" + funcSymbol;

                    if (stub.O32ArgSlots > 4)
                    {
                        string rawStubSymbol = "__psp_stub_" + funcSymbol;
                        int extraSlots = Math.Min(stub.O32ArgSlots, MaxPspArgSlots) - 4;

                        sb.Append('\n');
                        sb.Append("    .section .sceStub.text.").Append(libSymbol).Append('.').Append(funcSymbol).Append(",\"ax\",@progbits\n");
                        sb.Append("    .p2align 2\n");
                        sb.Append("    .type ").Append(rawStubSymbol).Append(", @function\n");
                        sb.Append("    .reloc ., R_MIPS_NONE, ").Append(stubLabel).Append('\n');
                        sb.Append(rawStubSymbol).Append(":\n");
                        sb.Append("    jr $ra\n");
                        sb.Append("    nop\n");
                        sb.Append('\n');
                        sb.Append("    .section .text.pspTrampoline.").Append(libSymbol).Append('.').Append(funcSymbol).Append(",\"ax\",@progbits\n");
                        sb.Append("    .p2align 2\n");
                        sb.Append("    .globl ").Append(stub.EntryPoint).Append('\n');
                        sb.Append("    .type ").Append(stub.EntryPoint).Append(", @function\n");
                        sb.Append(stub.EntryPoint).Append(":\n");

                        for (int s = 0; s < extraSlots; s++)
                        {
                            sb.Append("    lw $t").Append(s).Append(", ").Append(16 + (s * 4)).Append("($sp)\n");
                        }

                        sb.Append("    j ").Append(rawStubSymbol).Append('\n');
                        sb.Append("    nop\n");
                        sb.Append('\n');
                        sb.Append("    .section .rodata.sceNid.").Append(libSymbol).Append('.').Append(funcSymbol).Append(",\"a\",@progbits\n");
                        sb.Append("    .p2align 2\n");
                        sb.Append(nidLabel).Append(":\n");
                        sb.Append("    .word 0x").Append(stub.Nid.ToString("X8")).Append('\n');
                        sb.Append('\n');
                        sb.Append("    .section .lib.stub.").Append(libSymbol).Append('.').Append(funcSymbol).Append(",\"a\",@progbits\n");
                        sb.Append("    .p2align 2\n");
                        sb.Append(stubLabel).Append(":\n");
                        sb.Append("    .word ").Append(libNameLabel).Append('\n');
                        sb.Append("    .hword 0x").Append(stub.Version.ToString("X4")).Append('\n');
                        sb.Append("    .hword 0x").Append(stub.Flags.ToString("X4")).Append('\n');
                        sb.Append("    .byte 5\n");
                        sb.Append("    .byte 0\n");
                        sb.Append("    .hword 1\n");
                        sb.Append("    .word ").Append(nidLabel).Append('\n');
                        sb.Append("    .word ").Append(rawStubSymbol).Append('\n');
                    }
                    else
                    {
                        sb.Append('\n');
                        sb.Append("    .section .sceStub.text.").Append(libSymbol).Append('.').Append(funcSymbol).Append(",\"ax\",@progbits\n");
                        sb.Append("    .p2align 2\n");
                        sb.Append("    .globl ").Append(stub.EntryPoint).Append('\n');
                        sb.Append("    .type ").Append(stub.EntryPoint).Append(", @function\n");
                        sb.Append("    .reloc ., R_MIPS_NONE, ").Append(stubLabel).Append('\n');
                        sb.Append(stub.EntryPoint).Append(":\n");
                        sb.Append("    jr $ra\n");
                        sb.Append("    nop\n");
                        sb.Append('\n');
                        sb.Append("    .section .rodata.sceNid.").Append(libSymbol).Append('.').Append(funcSymbol).Append(",\"a\",@progbits\n");
                        sb.Append("    .p2align 2\n");
                        sb.Append(nidLabel).Append(":\n");
                        sb.Append("    .word 0x").Append(stub.Nid.ToString("X8")).Append('\n');
                        sb.Append('\n');
                        sb.Append("    .section .lib.stub.").Append(libSymbol).Append('.').Append(funcSymbol).Append(",\"a\",@progbits\n");
                        sb.Append("    .p2align 2\n");
                        sb.Append(stubLabel).Append(":\n");
                        sb.Append("    .word ").Append(libNameLabel).Append('\n');
                        sb.Append("    .hword 0x").Append(stub.Version.ToString("X4")).Append('\n');
                        sb.Append("    .hword 0x").Append(stub.Flags.ToString("X4")).Append('\n');
                        sb.Append("    .byte 5\n");
                        sb.Append("    .byte 0\n");
                        sb.Append("    .hword 1\n");
                        sb.Append("    .word ").Append(nidLabel).Append('\n');
                        sb.Append("    .word ").Append(stub.EntryPoint).Append('\n');
                    }
                }
            }

            return sb.ToString();
        }

        private static DiagnosticRecord? CheckOrphanImport(
            GeneratorAttributeSyntaxContext syntaxContext,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (syntaxContext.TargetSymbol is not IMethodSymbol methodSymbol)
            {
                return null;
            }

            INamedTypeSymbol? containingType = methodSymbol.ContainingType;

            if (containingType is null)
            {
                return null;
            }

            bool hasLibraryAttr = containingType.GetAttributes().Any(
                static attr => string.Equals(attr.AttributeClass?.ToDisplayString(), PspLibraryMetadataName, StringComparison.Ordinal));

            if (hasLibraryAttr)
            {
                return null;
            }

            SourceLocationInfo location = SourceLocationInfo.FromLocation(syntaxContext.TargetNode.GetLocation());

            return new DiagnosticRecord(DiagnosticDescriptors.InvalidLibraryClass, location, containingType.Name);
        }

        private static void CollectReferencedLibrariesFromNamespace(
            INamespaceSymbol ns,
            List<LibraryModel> destination,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            ImmutableArray<INamedTypeSymbol> types = ns.GetTypeMembers();

            for (int i = 0; i < types.Length; i++)
            {
                INamedTypeSymbol typeSymbol = types[i];
                AttributeData? libAttr = FindAttribute(typeSymbol.GetAttributes(), PspLibraryMetadataName);

                if (libAttr is not null && !typeSymbol.IsGenericType && typeSymbol.ContainingType is null)
                {
                    ReadLibraryAttributeArgs(libAttr, out string libraryName, out ushort flags, out ushort version);

                    if (IsValidLibraryName(libraryName))
                    {
                        List<StubEntryModel> stubs = new();
                        ImmutableArray<ISymbol> members = typeSymbol.GetMembers();

                        for (int m = 0; m < members.Length; m++)
                        {
                            if (members[m] is not IMethodSymbol methodSymbol ||
                                !methodSymbol.IsStatic ||
                                methodSymbol.IsGenericMethod)
                            {
                                continue;
                            }

                            AttributeData? importAttr = FindAttribute(methodSymbol.GetAttributes(), PspImportMetadataName);

                            if (importAttr is null)
                            {
                                continue;
                            }

                            bool hasNid = ReadImportAttributeArgs(importAttr, methodSymbol.Name, out uint nid, out string entryPoint);

                            if (hasNid && IsValidAssemblySymbol(entryPoint))
                            {
                                stubs.Add(new StubEntryModel(methodSymbol.Name, entryPoint, nid, flags, version, ComputeO32ArgSlots(methodSymbol), SourceLocationInfo.None));
                            }
                        }

                        if (stubs.Count > 0)
                        {
                            stubs.Sort(CompareStubs);

                            string namespaceName = typeSymbol.ContainingNamespace is { IsGlobalNamespace: false } containerNs
                                ? containerNs.ToDisplayString()
                                : string.Empty;

                            string fullClassName = string.IsNullOrWhiteSpace(namespaceName)
                                ? typeSymbol.Name
                                : namespaceName + "." + typeSymbol.Name;

                            destination.Add(new LibraryModel(
                                libraryName,
                                flags,
                                version,
                                namespaceName,
                                typeSymbol.Name,
                                fullClassName,
                                typeSymbol.DeclaredAccessibility,
                                typeSymbol.IsStatic,
                                isClassUnsafe: false,
                                stubs.ToImmutableArray(),
                                ImmutableArray<ImportMethodModel>.Empty));
                        }
                    }
                }
            }

            foreach (INamespaceSymbol childNs in ns.GetNamespaceMembers())
            {
                CollectReferencedLibrariesFromNamespace(childNs, destination, cancellationToken);
            }
        }

        private static int ComputeO32ArgSlots(IMethodSymbol methodSymbol)
        {
            int slots = 0;

            for (int i = 0; i < methodSymbol.Parameters.Length; i++)
            {
                IParameterSymbol parameter = methodSymbol.Parameters[i];
                ITypeSymbol parameterType = parameter.Type;

                if (parameterType is INamedTypeSymbol { EnumUnderlyingType: INamedTypeSymbol enumUnderlyingType })
                {
                    parameterType = enumUnderlyingType;
                }

                bool is64Bit = parameter.RefKind == RefKind.None &&
                    parameterType.SpecialType is SpecialType.System_Int64 or SpecialType.System_UInt64 or SpecialType.System_Double;

                if (is64Bit)
                {
                    if ((slots & 1) != 0)
                    {
                        slots++;
                    }

                    slots += 2;
                }
                else
                {
                    slots++;
                }
            }

            return slots;
        }

        private static int CompareStubs(StubEntryModel left, StubEntryModel right)
        {
            int nameCmp = string.CompareOrdinal(left.EntryPoint, right.EntryPoint);

            return nameCmp != 0 ? nameCmp : left.Nid.CompareTo(right.Nid);
        }

        private static void EmitEntryPointOutput(
            SourceProductionContext context,
            ImmutableArray<EntryPointParseResult?> candidates)
        {
            List<EntryPointModel> validEntries = new();
            List<(string DisplayName, SourceLocationInfo Location)> allEntryPoints = new();
            bool hasInvalidEntryPoint = false;

            for (int i = 0; i < candidates.Length; i++)
            {
                EntryPointParseResult? candidate = candidates[i];

                if (candidate is null)
                {
                    continue;
                }

                if (candidate.Diagnostic is not null)
                {
                    hasInvalidEntryPoint = true;
                    context.ReportDiagnostic(candidate.Diagnostic.ToDiagnostic());
                    allEntryPoints.Add((candidate.DisplayName, candidate.Location));

                    continue;
                }

                if (candidate.EntryPoint is not null)
                {
                    validEntries.Add(candidate.EntryPoint);
                    allEntryPoints.Add((candidate.EntryPoint.DisplayName, candidate.EntryPoint.Location));
                }
            }

            if (allEntryPoints.Count == 0)
            {
                return;
            }

            if (allEntryPoints.Count > 1)
            {
                allEntryPoints.Sort(static (left, right) =>
                {
                    int nameComparison = string.CompareOrdinal(left.DisplayName, right.DisplayName);

                    if (nameComparison != 0)
                    {
                        return nameComparison;
                    }

                    int pathComparison = string.CompareOrdinal(left.Location.FilePath, right.Location.FilePath);

                    return pathComparison != 0
                        ? pathComparison
                        : left.Location.Span.Start.CompareTo(right.Location.Span.Start);
                });

                for (int i = 1; i < allEntryPoints.Count; i++)
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        DiagnosticDescriptors.MultipleEntryPoints,
                        allEntryPoints[i].Location.ToLocation(),
                        allEntryPoints[i].DisplayName));
                }

                return;
            }

            if (hasInvalidEntryPoint || validEntries.Count != 1)
            {
                return;
            }

            EntryPointModel entryPoint = validEntries[0];
            StringBuilder sb = new();
            sb.AppendLine("// <auto-generated/>");
            sb.AppendLine("#nullable enable");
            sb.AppendLine();
            sb.AppendLine("namespace ZeroPsp.Generated");
            sb.AppendLine("{");
            sb.AppendLine("    internal static class ZeroPspGeneratedEntryPoint");
            sb.AppendLine("    {");
            sb.AppendLine("        #region Public Methods");
            sb.AppendLine();
            sb.AppendLine("        public static void Main()");
            sb.AppendLine("        {");
            sb.Append("            using (");
            sb.Append(entryPoint.QualifiedTypeName);
            sb.Append(" app = new ");
            sb.Append(entryPoint.QualifiedTypeName);
            sb.AppendLine("())");
            sb.AppendLine("            {");
            sb.AppendLine("                app.Run();");
            sb.AppendLine("            }");
            sb.AppendLine("        }");
            sb.AppendLine();
            sb.AppendLine("        [global::System.Runtime.InteropServices.UnmanagedCallersOnly(");
            sb.AppendLine("            CallConvs = [typeof(global::System.Runtime.CompilerServices.CallConvCdecl)],");
            sb.AppendLine("            EntryPoint = \"Program_Main\")]");
            sb.AppendLine("        public static void Program_Main()");
            sb.AppendLine("        {");
            sb.AppendLine("            Main();");
            sb.AppendLine("        }");
            sb.AppendLine();
            sb.AppendLine("        #endregion");
            sb.AppendLine("    }");
            sb.AppendLine("}");

            context.AddSource("ZeroPspGeneratedEntryPoint.g.cs", SourceText.From(sb.ToString(), Encoding.UTF8));
        }

        private static void EmitLibrariesAndStubs(
            SourceProductionContext context,
            ImmutableArray<LibraryParseResult?> libraryResults,
            ImmutableArray<DiagnosticRecord?> orphanDiagnostics,
            ReferencedLibrariesResult referencedLibraries)
        {
            for (int i = 0; i < orphanDiagnostics.Length; i++)
            {
                DiagnosticRecord? orphan = orphanDiagnostics[i];

                if (orphan is not null)
                {
                    context.ReportDiagnostic(orphan.ToDiagnostic());
                }
            }

            List<LibraryModel> sourceLibraries = new();

            for (int i = 0; i < libraryResults.Length; i++)
            {
                LibraryParseResult? result = libraryResults[i];

                if (result is null)
                {
                    continue;
                }

                for (int d = 0; d < result.Diagnostics.Length; d++)
                {
                    context.ReportDiagnostic(result.Diagnostics[d].ToDiagnostic());
                }

                if (result.Library is not null)
                {
                    sourceLibraries.Add(result.Library);
                }
            }

            sourceLibraries.Sort(static (left, right) =>
            {
                int libCmp = string.CompareOrdinal(left.LibraryName, right.LibraryName);

                return libCmp != 0 ? libCmp : string.CompareOrdinal(left.FullClassName, right.FullClassName);
            });

            for (int i = 0; i < sourceLibraries.Count; i++)
            {
                LibraryModel library = sourceLibraries[i];

                if (library.PartialMethods.Length > 0)
                {
                    string classSource = BuildPartialClassSource(library);
                    string hintName = SanitizeHintName(library.FullClassName) + ".PspImports.g.cs";
                    context.AddSource(hintName, SourceText.From(classSource, Encoding.UTF8));
                }
            }

            List<LibraryModel> allLibrariesForStubs = new(sourceLibraries.Count + referencedLibraries.Libraries.Length);
            allLibrariesForStubs.AddRange(sourceLibraries);
            allLibrariesForStubs.AddRange(referencedLibraries.Libraries);

            if (allLibrariesForStubs.Count == 0)
            {
                return;
            }

            Dictionary<string, GroupedStubLibrary> groupedByLibrary = new(StringComparer.Ordinal);
            Dictionary<string, StubEntryModel> globalEntryPoints = new(StringComparer.Ordinal);

            for (int i = 0; i < allLibrariesForStubs.Count; i++)
            {
                LibraryModel library = allLibrariesForStubs[i];

                if (!groupedByLibrary.TryGetValue(library.LibraryName, out GroupedStubLibrary? group))
                {
                    group = new GroupedStubLibrary(library.LibraryName);
                    groupedByLibrary.Add(library.LibraryName, group);
                }

                ImmutableArray<StubEntryModel> stubs = library.AllStubs;

                for (int j = 0; j < stubs.Length; j++)
                {
                    StubEntryModel stub = stubs[j];

                    // Source libraries are processed before referenced ones, so an earlier binding from a
                    // referenced assembly implies that this one comes from a referenced assembly as well.
                    if (group.StubsByNid.TryGetValue(stub.Nid, out StubEntryModel? sameNid))
                    {
                        if (stub.IsFromSource)
                        {
                            context.ReportDiagnostic(Diagnostic.Create(
                                DiagnosticDescriptors.DuplicateNid,
                                stub.Location.ToLocation(),
                                stub.Nid,
                                library.LibraryName));

                            continue;
                        }

                        if (string.Equals(sameNid.EntryPoint, stub.EntryPoint, StringComparison.Ordinal))
                        {
                            if (sameNid.O32ArgSlots != stub.O32ArgSlots)
                            {
                                context.ReportDiagnostic(Diagnostic.Create(
                                    DiagnosticDescriptors.InvalidImportMethod,
                                    sameNid.Location.ToLocation(),
                                    sameNid.MethodName,
                                    $"native entry point symbol '{stub.EntryPoint}' is also bound by a referenced assembly with a different argument layout"));
                            }

                            // The same function bound again by a referenced assembly shares the stub already emitted.
                            continue;
                        }
                    }
                    else
                    {
                        group.StubsByNid.Add(stub.Nid, stub);
                    }

                    if (globalEntryPoints.TryGetValue(stub.EntryPoint, out StubEntryModel? sameEntryPoint))
                    {
                        StubEntryModel reported = stub.IsFromSource ? stub : sameEntryPoint;

                        context.ReportDiagnostic(Diagnostic.Create(
                            DiagnosticDescriptors.InvalidImportMethod,
                            reported.Location.ToLocation(),
                            reported.MethodName,
                            $"duplicate native entry point symbol '{stub.EntryPoint}'"));

                        continue;
                    }

                    globalEntryPoints.Add(stub.EntryPoint, stub);
                    group.Stubs.Add(stub);
                }
            }

            List<GroupedStubLibrary> orderedGroups = groupedByLibrary.Values
                .Where(static g => g.Stubs.Count > 0)
                .ToList();

            if (orderedGroups.Count == 0)
            {
                return;
            }

            orderedGroups.Sort(static (left, right) => string.CompareOrdinal(left.LibraryName, right.LibraryName));

            for (int i = 0; i < orderedGroups.Count; i++)
            {
                orderedGroups[i].Stubs.Sort(CompareStubs);
            }

            string stubsAsm = BuildStubsAssembly(orderedGroups);
            StringBuilder sb = new();
            sb.AppendLine("// <auto-generated/>");
            sb.AppendLine("#nullable enable");
            sb.AppendLine();
            sb.AppendLine("namespace ZeroPsp.Generated");
            sb.AppendLine("{");
            sb.AppendLine("    internal static class ZeroPspGeneratedStubs");
            sb.AppendLine("    {");
            sb.AppendLine("        #region Fields");
            sb.AppendLine();
            sb.Append("        public const string StubsAssembly = @\"");
            sb.Append(EscapeVerbatimString(stubsAsm));
            sb.AppendLine("\";");
            sb.AppendLine();
            sb.AppendLine("        #endregion");
            sb.AppendLine("    }");
            sb.AppendLine("}");

            context.AddSource("ZeroPspGeneratedStubs.g.cs", SourceText.From(sb.ToString(), Encoding.UTF8));
        }

        private static void EmitModuleOutput(SourceProductionContext context, ModuleParseResult? result)
        {
            if (result is null)
            {
                return;
            }

            if (result.Diagnostic is not null)
            {
                context.ReportDiagnostic(result.Diagnostic.ToDiagnostic());

                return;
            }

            if (result.Module is null)
            {
                return;
            }

            string moduleAsm = BuildModuleInfoAssembly(result.Module);
            StringBuilder sb = new();
            sb.AppendLine("// <auto-generated/>");
            sb.AppendLine("#nullable enable");
            sb.AppendLine();
            sb.AppendLine("namespace ZeroPsp.Generated");
            sb.AppendLine("{");
            sb.AppendLine("    internal static class ZeroPspGeneratedModuleInfo");
            sb.AppendLine("    {");
            sb.AppendLine("        #region Fields");
            sb.AppendLine();
            sb.Append("        public const string ModuleInfoAssembly = @\"");
            sb.Append(EscapeVerbatimString(moduleAsm));
            sb.AppendLine("\";");
            sb.AppendLine();
            sb.AppendLine("        #endregion");
            sb.AppendLine("    }");
            sb.AppendLine("}");

            context.AddSource("ZeroPspGeneratedModuleInfo.g.cs", SourceText.From(sb.ToString(), Encoding.UTF8));
        }

        private static string EscapeAssemblyString(string value)
        {
            return value
                .Replace("\\", "\\\\")
                .Replace("\"", "\\\"");
        }

        private static string EscapeCSharpString(string value)
        {
            return value
                .Replace("\\", "\\\\")
                .Replace("\"", "\\\"");
        }

        private static string EscapeIdentifier(string identifier)
        {
            return SyntaxFacts.GetKeywordKind(identifier) != SyntaxKind.None
                ? "@" + identifier
                : identifier;
        }

        private static string EscapeVerbatimString(string value)
        {
            return value.Replace("\"", "\"\"");
        }

        private static EntryPointParseResult? ExtractEntryPointInfo(
            GeneratorAttributeSyntaxContext syntaxContext,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (syntaxContext.TargetSymbol is not INamedTypeSymbol typeSymbol ||
                syntaxContext.TargetNode is not ClassDeclarationSyntax classDecl)
            {
                return null;
            }

            SourceLocationInfo location = SourceLocationInfo.FromLocation(classDecl.Identifier.GetLocation());
            string displayName = typeSymbol.ToDisplayString();
            string? errorReason = null;

            if (typeSymbol.ContainingType is not null)
            {
                errorReason = "must be a top-level class";
            }
            else if (typeSymbol.IsStatic)
            {
                errorReason = "must not be static";
            }
            else if (typeSymbol.IsAbstract)
            {
                errorReason = "must not be abstract";
            }
            else if (typeSymbol.IsGenericType)
            {
                errorReason = "must not be generic";
            }
            else if (typeSymbol.DeclaredAccessibility != Accessibility.Public)
            {
                errorReason = "must be public";
            }
            else
            {
                INamedTypeSymbol? pspAppSymbol = syntaxContext.SemanticModel.Compilation.GetTypeByMetadataName(PspAppMetadataName);
                bool derivesFromPspApp = false;

                if (pspAppSymbol is not null)
                {
                    INamedTypeSymbol? baseType = typeSymbol.BaseType;

                    while (baseType is not null)
                    {
                        if (SymbolEqualityComparer.Default.Equals(baseType, pspAppSymbol))
                        {
                            derivesFromPspApp = true;
                            break;
                        }

                        baseType = baseType.BaseType;
                    }
                }

                if (!derivesFromPspApp)
                {
                    errorReason = "must derive from ZeroPsp.Core.PspApp";
                }
                else
                {
                    bool hasPublicParameterlessCtor = typeSymbol.InstanceConstructors.Any(
                        static c => c.Parameters.Length == 0 && c.DeclaredAccessibility == Accessibility.Public);

                    if (!hasPublicParameterlessCtor)
                    {
                        errorReason = "must declare a public parameterless constructor";
                    }
                }
            }

            if (errorReason is not null)
            {
                DiagnosticRecord diagnostic = new(DiagnosticDescriptors.InvalidEntryPoint, location, displayName, errorReason);

                return new EntryPointParseResult(null, diagnostic, displayName, location);
            }

            string qualifiedTypeName = typeSymbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            EntryPointModel model = new(qualifiedTypeName, displayName, location);

            return new EntryPointParseResult(model, null, displayName, location);
        }

        private static LibraryParseResult? ExtractLibraryInfo(
            GeneratorAttributeSyntaxContext syntaxContext,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (syntaxContext.TargetSymbol is not INamedTypeSymbol typeSymbol ||
                syntaxContext.TargetNode is not ClassDeclarationSyntax classDecl)
            {
                return null;
            }

            List<DiagnosticRecord> diagnostics = new();
            AttributeData libraryAttr = syntaxContext.Attributes[0];
            SourceLocationInfo attrLocation = SourceLocationInfo.FromLocation(
                libraryAttr.ApplicationSyntaxReference?.GetSyntax(cancellationToken).GetLocation()
                ?? classDecl.Identifier.GetLocation());

            ReadLibraryAttributeArgs(libraryAttr, out string libraryName, out ushort flags, out ushort version);

            if (!IsValidLibraryName(libraryName))
            {
                diagnostics.Add(new DiagnosticRecord(DiagnosticDescriptors.InvalidLibraryName, attrLocation, libraryName));

                return new LibraryParseResult(null, diagnostics.ToImmutableArray());
            }

            bool isPartial = classDecl.Modifiers.Any(SyntaxKind.PartialKeyword);

            if (!isPartial || typeSymbol.IsGenericType || typeSymbol.ContainingType is not null)
            {
                diagnostics.Add(new DiagnosticRecord(
                    DiagnosticDescriptors.InvalidLibraryClass,
                    SourceLocationInfo.FromLocation(classDecl.Identifier.GetLocation()),
                    typeSymbol.Name));

                return new LibraryParseResult(null, diagnostics.ToImmutableArray());
            }

            bool isClassUnsafe = false;

            for (int i = 0; i < typeSymbol.DeclaringSyntaxReferences.Length; i++)
            {
                if (typeSymbol.DeclaringSyntaxReferences[i].GetSyntax(cancellationToken) is ClassDeclarationSyntax decl &&
                    decl.Modifiers.Any(SyntaxKind.UnsafeKeyword))
                {
                    isClassUnsafe = true;
                    break;
                }
            }

            List<StubEntryModel> stubs = new();
            List<ImportMethodModel> partialMethods = new();
            ImmutableArray<ISymbol> members = typeSymbol.GetMembers();

            for (int i = 0; i < members.Length; i++)
            {
                if (members[i] is not IMethodSymbol methodSymbol)
                {
                    continue;
                }

                AttributeData? importAttr = FindAttribute(methodSymbol.GetAttributes(), PspImportMetadataName);

                if (importAttr is null)
                {
                    continue;
                }

                SourceLocationInfo methodLocation = methodSymbol.Locations.Length > 0
                    ? SourceLocationInfo.FromLocation(methodSymbol.Locations[0])
                    : attrLocation;

                if (methodSymbol.IsGenericMethod)
                {
                    diagnostics.Add(new DiagnosticRecord(
                        DiagnosticDescriptors.InvalidImportMethod,
                        methodLocation,
                        methodSymbol.Name,
                        "generic [PspImport] methods are not supported"));

                    continue;
                }

                if (!methodSymbol.IsStatic || (!methodSymbol.IsPartialDefinition && !methodSymbol.IsExtern))
                {
                    diagnostics.Add(new DiagnosticRecord(
                        DiagnosticDescriptors.InvalidImportMethod,
                        methodLocation,
                        methodSymbol.Name,
                        "method must be static and either partial or extern"));

                    continue;
                }

                bool hasNid = ReadImportAttributeArgs(importAttr, methodSymbol.Name, out uint nid, out string entryPoint);

                if (!hasNid)
                {
                    diagnostics.Add(new DiagnosticRecord(
                        DiagnosticDescriptors.InvalidImportMethod,
                        methodLocation,
                        methodSymbol.Name,
                        "no NID was specified; pass it as the constructor argument or the Nid property"));

                    continue;
                }

                if (!IsValidAssemblySymbol(entryPoint))
                {
                    diagnostics.Add(new DiagnosticRecord(
                        DiagnosticDescriptors.InvalidImportMethod,
                        methodLocation,
                        methodSymbol.Name,
                        $"entry point '{entryPoint}' is not a valid MIPS assembly symbol"));

                    continue;
                }

                string? floatParameterName = FindFloatParameterName(methodSymbol);

                if (floatParameterName is not null)
                {
                    diagnostics.Add(new DiagnosticRecord(
                        DiagnosticDescriptors.InvalidImportMethod,
                        methodLocation,
                        methodSymbol.Name,
                        $"parameter '{floatParameterName}' is a float; PSP system calls take float arguments in FPU registers, which import stubs cannot marshal"));

                    continue;
                }

                int argSlots = ComputeO32ArgSlots(methodSymbol);

                if (argSlots > MaxPspArgSlots)
                {
                    diagnostics.Add(new DiagnosticRecord(
                        DiagnosticDescriptors.InvalidImportMethod,
                        methodLocation,
                        methodSymbol.Name,
                        $"signature needs {argSlots} argument register slots but PSP system calls accept at most {MaxPspArgSlots}"));

                    continue;
                }

                stubs.Add(new StubEntryModel(methodSymbol.Name, entryPoint, nid, flags, version, argSlots, methodLocation));

                if (methodSymbol.IsPartialDefinition)
                {
                    bool methodHasUnsafeModifier = false;
                    bool methodHasExplicitAccessibility = false;

                    for (int r = 0; r < methodSymbol.DeclaringSyntaxReferences.Length; r++)
                    {
                        if (methodSymbol.DeclaringSyntaxReferences[r].GetSyntax(cancellationToken) is not MethodDeclarationSyntax methodDecl)
                        {
                            continue;
                        }

                        if (methodDecl.Modifiers.Any(SyntaxKind.UnsafeKeyword))
                        {
                            methodHasUnsafeModifier = true;
                        }

                        if (methodDecl.Modifiers.Any(SyntaxKind.PublicKeyword) ||
                            methodDecl.Modifiers.Any(SyntaxKind.InternalKeyword) ||
                            methodDecl.Modifiers.Any(SyntaxKind.ProtectedKeyword) ||
                            methodDecl.Modifiers.Any(SyntaxKind.PrivateKeyword))
                        {
                            methodHasExplicitAccessibility = true;
                        }
                    }

                    ImmutableArray<ImportParameterModel>.Builder paramBuilder = ImmutableArray.CreateBuilder<ImportParameterModel>(methodSymbol.Parameters.Length);

                    for (int p = 0; p < methodSymbol.Parameters.Length; p++)
                    {
                        IParameterSymbol param = methodSymbol.Parameters[p];
                        paramBuilder.Add(new ImportParameterModel(
                            param.Name,
                            param.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                            param.RefKind,
                            isThis: p == 0 && methodSymbol.IsExtensionMethod));
                    }

                    partialMethods.Add(new ImportMethodModel(
                        methodSymbol.DeclaredAccessibility,
                        methodHasExplicitAccessibility,
                        methodHasUnsafeModifier,
                        methodSymbol.ReturnsVoid,
                        methodSymbol.ReturnType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                        methodSymbol.Name,
                        entryPoint,
                        paramBuilder.MoveToImmutable()));
                }
            }

            stubs.Sort(CompareStubs);
            partialMethods.Sort(static (left, right) => string.CompareOrdinal(left.MethodName, right.MethodName));

            string namespaceName = typeSymbol.ContainingNamespace is { IsGlobalNamespace: false } ns
                ? ns.ToDisplayString()
                : string.Empty;

            string fullClassName = string.IsNullOrWhiteSpace(namespaceName)
                ? typeSymbol.Name
                : namespaceName + "." + typeSymbol.Name;

            LibraryModel model = new(
                libraryName,
                flags,
                version,
                namespaceName,
                typeSymbol.Name,
                fullClassName,
                typeSymbol.DeclaredAccessibility,
                typeSymbol.IsStatic,
                isClassUnsafe,
                stubs.ToImmutableArray(),
                partialMethods.ToImmutableArray());

            return new LibraryParseResult(model, diagnostics.ToImmutableArray());
        }

        private static ModuleParseResult? ExtractModuleInfo(Compilation compilation, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            INamedTypeSymbol? attrType = compilation.GetTypeByMetadataName(PspModuleMetadataName);

            if (attrType is null)
            {
                return null;
            }

            AttributeData? moduleAttr = null;

            foreach (AttributeData attr in compilation.Assembly.GetAttributes())
            {
                if (SymbolEqualityComparer.Default.Equals(attr.AttributeClass, attrType))
                {
                    moduleAttr = attr;
                    break;
                }
            }

            if (moduleAttr is null)
            {
                return null;
            }

            SourceLocationInfo location = SourceLocationInfo.FromLocation(
                moduleAttr.ApplicationSyntaxReference?.GetSyntax(cancellationToken).GetLocation() ?? Location.None);

            string name = moduleAttr.ConstructorArguments.Length > 0 && moduleAttr.ConstructorArguments[0].Value is string rawName
                ? rawName
                : string.Empty;

            ushort attributes = 0;
            byte major = 1;
            byte minor = 0;

            foreach (KeyValuePair<string, TypedConstant> named in moduleAttr.NamedArguments)
            {
                if (string.Equals(named.Key, "Attributes", StringComparison.Ordinal) && named.Value.Value is ushort a)
                {
                    attributes = a;
                }
                else if (string.Equals(named.Key, "Major", StringComparison.Ordinal) && named.Value.Value is byte mj)
                {
                    major = mj;
                }
                else if (string.Equals(named.Key, "Minor", StringComparison.Ordinal) && named.Value.Value is byte mn)
                {
                    minor = mn;
                }
            }

            if (!IsValidModuleName(name))
            {
                return new ModuleParseResult(
                    null,
                    new DiagnosticRecord(DiagnosticDescriptors.InvalidModuleName, location, name));
            }

            return new ModuleParseResult(new ModuleModel(name, attributes, major, minor), null);
        }

        private static ReferencedLibrariesResult ExtractReferencedLibraries(Compilation compilation, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            INamedTypeSymbol? moduleAttrType = compilation.GetTypeByMetadataName(PspModuleMetadataName);

            if (moduleAttrType is null)
            {
                return ReferencedLibrariesResult.Empty;
            }

            bool hasModuleAttr = false;

            foreach (AttributeData attr in compilation.Assembly.GetAttributes())
            {
                if (SymbolEqualityComparer.Default.Equals(attr.AttributeClass, moduleAttrType))
                {
                    hasModuleAttr = true;
                    break;
                }
            }

            if (!hasModuleAttr)
            {
                return ReferencedLibrariesResult.Empty;
            }

            List<LibraryModel> libraries = new();

            foreach (IAssemblySymbol referencedAssembly in compilation.SourceModule.ReferencedAssemblySymbols)
            {
                if (!ReferencesSysAssembly(referencedAssembly))
                {
                    continue;
                }

                CollectReferencedLibrariesFromNamespace(referencedAssembly.GlobalNamespace, libraries, cancellationToken);
            }

            libraries.Sort(static (left, right) =>
            {
                int libCmp = string.CompareOrdinal(left.LibraryName, right.LibraryName);

                return libCmp != 0 ? libCmp : string.CompareOrdinal(left.FullClassName, right.FullClassName);
            });

            return new ReferencedLibrariesResult(libraries.ToImmutableArray());
        }

        private static AttributeData? FindAttribute(ImmutableArray<AttributeData> attributes, string fullMetadataName)
        {
            for (int i = 0; i < attributes.Length; i++)
            {
                if (string.Equals(attributes[i].AttributeClass?.ToDisplayString(), fullMetadataName, StringComparison.Ordinal))
                {
                    return attributes[i];
                }
            }

            return null;
        }

        private static string? FindFloatParameterName(IMethodSymbol methodSymbol)
        {
            for (int i = 0; i < methodSymbol.Parameters.Length; i++)
            {
                IParameterSymbol parameter = methodSymbol.Parameters[i];

                if (parameter.RefKind == RefKind.None && parameter.Type.SpecialType == SpecialType.System_Single)
                {
                    return parameter.Name;
                }
            }

            return null;
        }

        private static string FormatAccessibility(Accessibility accessibility)
        {
            return accessibility switch
            {
                Accessibility.Public => "public",
                Accessibility.Internal => "internal",
                Accessibility.Protected => "protected",
                Accessibility.ProtectedOrInternal => "protected internal",
                Accessibility.ProtectedAndInternal => "private protected",
                _ => "private"
            };
        }

        private static bool IsValidAssemblySymbol(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            char first = value[0];
            bool validFirst = (first >= 'a' && first <= 'z') ||
                (first >= 'A' && first <= 'Z') ||
                first == '_' ||
                first == '.';

            if (!validFirst)
            {
                return false;
            }

            for (int i = 1; i < value.Length; i++)
            {
                char ch = value[i];
                bool validChar = (ch >= 'a' && ch <= 'z') ||
                    (ch >= 'A' && ch <= 'Z') ||
                    (ch >= '0' && ch <= '9') ||
                    ch == '_' ||
                    ch == '.' ||
                    ch == '$';

                if (!validChar)
                {
                    return false;
                }
            }

            return true;
        }

        private static bool IsValidLibraryName(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return false;
            }

            for (int i = 0; i < name.Length; i++)
            {
                char ch = name[i];

                if (ch <= 0x20 || ch > 0x7E || ch == '"' || ch == '\\')
                {
                    return false;
                }
            }

            return true;
        }

        private static bool IsValidModuleName(string name)
        {
            if (string.IsNullOrWhiteSpace(name) || name.Length > 27)
            {
                return false;
            }

            for (int i = 0; i < name.Length; i++)
            {
                char ch = name[i];

                if (ch < 0x20 || ch > 0x7E)
                {
                    return false;
                }
            }

            return true;
        }

        private static bool ReadImportAttributeArgs(
            AttributeData importAttr,
            string defaultEntryPoint,
            out uint nid,
            out string entryPoint)
        {
            bool hasNid = false;
            nid = 0u;
            entryPoint = defaultEntryPoint;

            if (importAttr.ConstructorArguments.Length > 0 && importAttr.ConstructorArguments[0].Value is uint ctorNid)
            {
                nid = ctorNid;
                hasNid = true;
            }

            foreach (KeyValuePair<string, TypedConstant> named in importAttr.NamedArguments)
            {
                if (string.Equals(named.Key, "Nid", StringComparison.Ordinal) && named.Value.Value is uint namedNid)
                {
                    nid = namedNid;
                    hasNid = true;
                }
                else if (string.Equals(named.Key, "EntryPoint", StringComparison.Ordinal) &&
                    named.Value.Value is string ep &&
                    !string.IsNullOrWhiteSpace(ep))
                {
                    entryPoint = ep;
                }
            }

            return hasNid;
        }

        private static void ReadLibraryAttributeArgs(
            AttributeData libraryAttr,
            out string libraryName,
            out ushort flags,
            out ushort version)
        {
            libraryName = libraryAttr.ConstructorArguments.Length > 0 && libraryAttr.ConstructorArguments[0].Value is string nameValue
                ? nameValue
                : string.Empty;

            flags = 0x4001;
            version = 0x0000;

            foreach (KeyValuePair<string, TypedConstant> named in libraryAttr.NamedArguments)
            {
                if (string.Equals(named.Key, "Flags", StringComparison.Ordinal) && named.Value.Value is ushort f)
                {
                    flags = f;
                }
                else if (string.Equals(named.Key, "Version", StringComparison.Ordinal) && named.Value.Value is ushort v)
                {
                    version = v;
                }
            }
        }

        private static bool ReferencesSysAssembly(IAssemblySymbol assembly)
        {
            if (string.Equals(assembly.Name, SysAssemblyName, StringComparison.Ordinal))
            {
                return true;
            }

            foreach (IModuleSymbol module in assembly.Modules)
            {
                foreach (AssemblyIdentity identity in module.ReferencedAssemblies)
                {
                    if (string.Equals(identity.Name, SysAssemblyName, StringComparison.Ordinal))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static string SanitizeAssemblyIdentifier(string value)
        {
            StringBuilder sb = new(value.Length);

            for (int i = 0; i < value.Length; i++)
            {
                char ch = value[i];
                bool isIdentChar = (ch >= 'a' && ch <= 'z') ||
                    (ch >= 'A' && ch <= 'Z') ||
                    (ch >= '0' && ch <= '9') ||
                    ch == '_';

                sb.Append(isIdentChar ? ch : '_');
            }

            return sb.ToString();
        }

        private static string SanitizeHintName(string fullClassName)
        {
            return fullClassName.Replace('<', '_').Replace('>', '_');
        }

        #endregion
    }

    internal sealed class DiagnosticRecord : IEquatable<DiagnosticRecord>
    {
        #region Fields

        private readonly string[] _args;
        private readonly DiagnosticDescriptor _descriptor;
        private readonly SourceLocationInfo _location;

        #endregion

        #region Properties

        public string[] Args => _args;

        public DiagnosticDescriptor Descriptor => _descriptor;

        public SourceLocationInfo Location => _location;

        #endregion

        #region Constructors

        public DiagnosticRecord(DiagnosticDescriptor descriptor, SourceLocationInfo location, params object[] args)
        {
            _descriptor = descriptor;
            _location = location;
            _args = args.Select(static a => a?.ToString() ?? string.Empty).ToArray();
        }

        #endregion

        #region Public Methods

        public bool Equals(DiagnosticRecord? other)
        {
            if (other is null)
            {
                return false;
            }

            if (ReferenceEquals(this, other))
            {
                return true;
            }

            if (!string.Equals(_descriptor.Id, other._descriptor.Id, StringComparison.Ordinal) ||
                !_location.Equals(other._location) ||
                _args.Length != other._args.Length)
            {
                return false;
            }

            for (int i = 0; i < _args.Length; i++)
            {
                if (!string.Equals(_args[i], other._args[i], StringComparison.Ordinal))
                {
                    return false;
                }
            }

            return true;
        }

        public override bool Equals(object? obj)
        {
            return obj is DiagnosticRecord other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = StringComparer.Ordinal.GetHashCode(_descriptor.Id);
                hash = (hash * 397) ^ _location.GetHashCode();

                for (int i = 0; i < _args.Length; i++)
                {
                    hash = (hash * 397) ^ StringComparer.Ordinal.GetHashCode(_args[i]);
                }

                return hash;
            }
        }

        public Diagnostic ToDiagnostic()
        {
            object[] formatArgs = new object[_args.Length];

            for (int i = 0; i < _args.Length; i++)
            {
                formatArgs[i] = _args[i];
            }

            return Diagnostic.Create(_descriptor, _location.ToLocation(), formatArgs);
        }

        #endregion
    }

    internal sealed class EntryPointModel : IEquatable<EntryPointModel>
    {
        #region Fields

        private readonly string _displayName;
        private readonly SourceLocationInfo _location;
        private readonly string _qualifiedTypeName;

        #endregion

        #region Properties

        public string DisplayName => _displayName;

        public SourceLocationInfo Location => _location;

        public string QualifiedTypeName => _qualifiedTypeName;

        #endregion

        #region Constructors

        public EntryPointModel(string qualifiedTypeName, string displayName, SourceLocationInfo location)
        {
            _qualifiedTypeName = qualifiedTypeName;
            _displayName = displayName;
            _location = location;
        }

        #endregion

        #region Public Methods

        public bool Equals(EntryPointModel? other)
        {
            if (other is null)
            {
                return false;
            }

            if (ReferenceEquals(this, other))
            {
                return true;
            }

            return string.Equals(_qualifiedTypeName, other._qualifiedTypeName, StringComparison.Ordinal) &&
                string.Equals(_displayName, other._displayName, StringComparison.Ordinal) &&
                _location.Equals(other._location);
        }

        public override bool Equals(object? obj)
        {
            return obj is EntryPointModel other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = StringComparer.Ordinal.GetHashCode(_qualifiedTypeName);
                hash = (hash * 397) ^ StringComparer.Ordinal.GetHashCode(_displayName);
                hash = (hash * 397) ^ _location.GetHashCode();

                return hash;
            }
        }

        #endregion
    }

    internal sealed class EntryPointParseResult : IEquatable<EntryPointParseResult>
    {
        #region Fields

        private readonly DiagnosticRecord? _diagnostic;
        private readonly string _displayName;
        private readonly EntryPointModel? _entryPoint;
        private readonly SourceLocationInfo _location;

        #endregion

        #region Properties

        public DiagnosticRecord? Diagnostic => _diagnostic;

        public string DisplayName => _displayName;

        public EntryPointModel? EntryPoint => _entryPoint;

        public SourceLocationInfo Location => _location;

        #endregion

        #region Constructors

        public EntryPointParseResult(
            EntryPointModel? entryPoint,
            DiagnosticRecord? diagnostic,
            string displayName,
            SourceLocationInfo location)
        {
            _entryPoint = entryPoint;
            _diagnostic = diagnostic;
            _displayName = displayName;
            _location = location;
        }

        #endregion

        #region Public Methods

        public bool Equals(EntryPointParseResult? other)
        {
            if (other is null)
            {
                return false;
            }

            if (ReferenceEquals(this, other))
            {
                return true;
            }

            return Equals(_entryPoint, other._entryPoint) &&
                Equals(_diagnostic, other._diagnostic) &&
                string.Equals(_displayName, other._displayName, StringComparison.Ordinal) &&
                _location.Equals(other._location);
        }

        public override bool Equals(object? obj)
        {
            return obj is EntryPointParseResult other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = _entryPoint?.GetHashCode() ?? 0;
                hash = (hash * 397) ^ (_diagnostic?.GetHashCode() ?? 0);
                hash = (hash * 397) ^ StringComparer.Ordinal.GetHashCode(_displayName);
                hash = (hash * 397) ^ _location.GetHashCode();

                return hash;
            }
        }

        #endregion
    }

    internal sealed class GroupedStubLibrary
    {
        #region Fields

        private readonly string _libraryName;
        private readonly List<StubEntryModel> _stubs = new();
        private readonly Dictionary<uint, StubEntryModel> _stubsByNid = new();

        #endregion

        #region Properties

        public string LibraryName => _libraryName;

        public List<StubEntryModel> Stubs => _stubs;

        public Dictionary<uint, StubEntryModel> StubsByNid => _stubsByNid;

        #endregion

        #region Constructors

        public GroupedStubLibrary(string libraryName)
        {
            _libraryName = libraryName;
        }

        #endregion
    }

    internal sealed class ImportMethodModel : IEquatable<ImportMethodModel>
    {
        #region Fields

        private readonly Accessibility _accessibility;
        private readonly string _entryPoint;
        private readonly bool _hasExplicitAccessibility;
        private readonly bool _isUnsafe;
        private readonly string _methodName;
        private readonly ImmutableArray<ImportParameterModel> _parameters;
        private readonly bool _returnsVoid;
        private readonly string _returnType;

        #endregion

        #region Properties

        public Accessibility Accessibility => _accessibility;

        public string EntryPoint => _entryPoint;

        public bool HasExplicitAccessibility => _hasExplicitAccessibility;

        public bool IsUnsafe => _isUnsafe;

        public string MethodName => _methodName;

        public ImmutableArray<ImportParameterModel> Parameters => _parameters;

        public bool ReturnsVoid => _returnsVoid;

        public string ReturnType => _returnType;

        #endregion

        #region Constructors

        public ImportMethodModel(
            Accessibility accessibility,
            bool hasExplicitAccessibility,
            bool isUnsafe,
            bool returnsVoid,
            string returnType,
            string methodName,
            string entryPoint,
            ImmutableArray<ImportParameterModel> parameters)
        {
            _accessibility = accessibility;
            _hasExplicitAccessibility = hasExplicitAccessibility;
            _isUnsafe = isUnsafe;
            _returnsVoid = returnsVoid;
            _returnType = returnType;
            _methodName = methodName;
            _entryPoint = entryPoint;
            _parameters = parameters;
        }

        #endregion

        #region Public Methods

        public bool Equals(ImportMethodModel? other)
        {
            if (other is null)
            {
                return false;
            }

            if (ReferenceEquals(this, other))
            {
                return true;
            }

            return _accessibility == other._accessibility &&
                _hasExplicitAccessibility == other._hasExplicitAccessibility &&
                _isUnsafe == other._isUnsafe &&
                _returnsVoid == other._returnsVoid &&
                string.Equals(_returnType, other._returnType, StringComparison.Ordinal) &&
                string.Equals(_methodName, other._methodName, StringComparison.Ordinal) &&
                string.Equals(_entryPoint, other._entryPoint, StringComparison.Ordinal) &&
                _parameters.SequenceEqual(other._parameters);
        }

        public override bool Equals(object? obj)
        {
            return obj is ImportMethodModel other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = (int)_accessibility;
                hash = (hash * 397) ^ _hasExplicitAccessibility.GetHashCode();
                hash = (hash * 397) ^ _isUnsafe.GetHashCode();
                hash = (hash * 397) ^ _returnsVoid.GetHashCode();
                hash = (hash * 397) ^ StringComparer.Ordinal.GetHashCode(_returnType);
                hash = (hash * 397) ^ StringComparer.Ordinal.GetHashCode(_methodName);
                hash = (hash * 397) ^ StringComparer.Ordinal.GetHashCode(_entryPoint);

                for (int i = 0; i < _parameters.Length; i++)
                {
                    hash = (hash * 397) ^ _parameters[i].GetHashCode();
                }

                return hash;
            }
        }

        #endregion
    }

    internal sealed class ImportParameterModel : IEquatable<ImportParameterModel>
    {
        #region Fields

        private readonly bool _isThis;
        private readonly string _name;
        private readonly RefKind _refKind;
        private readonly string _typeName;

        #endregion

        #region Properties

        public bool IsThis => _isThis;

        public string Name => _name;

        public RefKind RefKind => _refKind;

        public string TypeName => _typeName;

        #endregion

        #region Constructors

        public ImportParameterModel(string name, string typeName, RefKind refKind, bool isThis)
        {
            _name = name;
            _typeName = typeName;
            _refKind = refKind;
            _isThis = isThis;
        }

        #endregion

        #region Public Methods

        public bool Equals(ImportParameterModel? other)
        {
            if (other is null)
            {
                return false;
            }

            if (ReferenceEquals(this, other))
            {
                return true;
            }

            return _refKind == other._refKind &&
                _isThis == other._isThis &&
                string.Equals(_name, other._name, StringComparison.Ordinal) &&
                string.Equals(_typeName, other._typeName, StringComparison.Ordinal);
        }

        public override bool Equals(object? obj)
        {
            return obj is ImportParameterModel other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = (int)_refKind;
                hash = (hash * 397) ^ _isThis.GetHashCode();
                hash = (hash * 397) ^ StringComparer.Ordinal.GetHashCode(_name);
                hash = (hash * 397) ^ StringComparer.Ordinal.GetHashCode(_typeName);

                return hash;
            }
        }

        #endregion
    }

    internal sealed class LibraryModel : IEquatable<LibraryModel>
    {
        #region Fields

        private readonly Accessibility _accessibility;
        private readonly ImmutableArray<StubEntryModel> _allStubs;
        private readonly string _className;
        private readonly ushort _flags;
        private readonly string _fullClassName;
        private readonly bool _isClassUnsafe;
        private readonly bool _isStatic;
        private readonly string _libraryName;
        private readonly string _namespaceName;
        private readonly ImmutableArray<ImportMethodModel> _partialMethods;
        private readonly ushort _version;

        #endregion

        #region Properties

        public Accessibility Accessibility => _accessibility;

        public ImmutableArray<StubEntryModel> AllStubs => _allStubs;

        public string ClassName => _className;

        public ushort Flags => _flags;

        public string FullClassName => _fullClassName;

        public bool IsClassUnsafe => _isClassUnsafe;

        public bool IsStatic => _isStatic;

        public string LibraryName => _libraryName;

        public string NamespaceName => _namespaceName;

        public ImmutableArray<ImportMethodModel> PartialMethods => _partialMethods;

        public ushort Version => _version;

        #endregion

        #region Constructors

        public LibraryModel(
            string libraryName,
            ushort flags,
            ushort version,
            string namespaceName,
            string className,
            string fullClassName,
            Accessibility accessibility,
            bool isStatic,
            bool isClassUnsafe,
            ImmutableArray<StubEntryModel> allStubs,
            ImmutableArray<ImportMethodModel> partialMethods)
        {
            _libraryName = libraryName;
            _flags = flags;
            _version = version;
            _namespaceName = namespaceName;
            _className = className;
            _fullClassName = fullClassName;
            _accessibility = accessibility;
            _isStatic = isStatic;
            _isClassUnsafe = isClassUnsafe;
            _allStubs = allStubs;
            _partialMethods = partialMethods;
        }

        #endregion

        #region Public Methods

        public bool Equals(LibraryModel? other)
        {
            if (other is null)
            {
                return false;
            }

            if (ReferenceEquals(this, other))
            {
                return true;
            }

            return _flags == other._flags &&
                _version == other._version &&
                _accessibility == other._accessibility &&
                _isStatic == other._isStatic &&
                _isClassUnsafe == other._isClassUnsafe &&
                string.Equals(_libraryName, other._libraryName, StringComparison.Ordinal) &&
                string.Equals(_namespaceName, other._namespaceName, StringComparison.Ordinal) &&
                string.Equals(_className, other._className, StringComparison.Ordinal) &&
                string.Equals(_fullClassName, other._fullClassName, StringComparison.Ordinal) &&
                _allStubs.SequenceEqual(other._allStubs) &&
                _partialMethods.SequenceEqual(other._partialMethods);
        }

        public override bool Equals(object? obj)
        {
            return obj is LibraryModel other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = StringComparer.Ordinal.GetHashCode(_libraryName);
                hash = (hash * 397) ^ _flags;
                hash = (hash * 397) ^ _version;
                hash = (hash * 397) ^ StringComparer.Ordinal.GetHashCode(_fullClassName);
                hash = (hash * 397) ^ _isClassUnsafe.GetHashCode();

                for (int i = 0; i < _allStubs.Length; i++)
                {
                    hash = (hash * 397) ^ _allStubs[i].GetHashCode();
                }

                for (int i = 0; i < _partialMethods.Length; i++)
                {
                    hash = (hash * 397) ^ _partialMethods[i].GetHashCode();
                }

                return hash;
            }
        }

        #endregion
    }

    internal sealed class LibraryParseResult : IEquatable<LibraryParseResult>
    {
        #region Fields

        private readonly ImmutableArray<DiagnosticRecord> _diagnostics;
        private readonly LibraryModel? _library;

        #endregion

        #region Properties

        public ImmutableArray<DiagnosticRecord> Diagnostics => _diagnostics;

        public LibraryModel? Library => _library;

        #endregion

        #region Constructors

        public LibraryParseResult(LibraryModel? library, ImmutableArray<DiagnosticRecord> diagnostics)
        {
            _library = library;
            _diagnostics = diagnostics;
        }

        #endregion

        #region Public Methods

        public bool Equals(LibraryParseResult? other)
        {
            if (other is null)
            {
                return false;
            }

            if (ReferenceEquals(this, other))
            {
                return true;
            }

            return Equals(_library, other._library) &&
                _diagnostics.SequenceEqual(other._diagnostics);
        }

        public override bool Equals(object? obj)
        {
            return obj is LibraryParseResult other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = _library?.GetHashCode() ?? 0;

                for (int i = 0; i < _diagnostics.Length; i++)
                {
                    hash = (hash * 397) ^ _diagnostics[i].GetHashCode();
                }

                return hash;
            }
        }

        #endregion
    }

    internal sealed class ModuleModel : IEquatable<ModuleModel>
    {
        #region Fields

        private readonly ushort _attributes;
        private readonly byte _major;
        private readonly byte _minor;
        private readonly string _name;

        #endregion

        #region Properties

        public ushort Attributes => _attributes;

        public byte Major => _major;

        public byte Minor => _minor;

        public string Name => _name;

        #endregion

        #region Constructors

        public ModuleModel(string name, ushort attributes, byte major, byte minor)
        {
            _name = name;
            _attributes = attributes;
            _major = major;
            _minor = minor;
        }

        #endregion

        #region Public Methods

        public bool Equals(ModuleModel? other)
        {
            if (other is null)
            {
                return false;
            }

            if (ReferenceEquals(this, other))
            {
                return true;
            }

            return _attributes == other._attributes &&
                _major == other._major &&
                _minor == other._minor &&
                string.Equals(_name, other._name, StringComparison.Ordinal);
        }

        public override bool Equals(object? obj)
        {
            return obj is ModuleModel other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = StringComparer.Ordinal.GetHashCode(_name);
                hash = (hash * 397) ^ _attributes;
                hash = (hash * 397) ^ _major;
                hash = (hash * 397) ^ _minor;

                return hash;
            }
        }

        #endregion
    }

    internal sealed class ModuleParseResult : IEquatable<ModuleParseResult>
    {
        #region Fields

        private readonly DiagnosticRecord? _diagnostic;
        private readonly ModuleModel? _module;

        #endregion

        #region Properties

        public DiagnosticRecord? Diagnostic => _diagnostic;

        public ModuleModel? Module => _module;

        #endregion

        #region Constructors

        public ModuleParseResult(ModuleModel? module, DiagnosticRecord? diagnostic)
        {
            _module = module;
            _diagnostic = diagnostic;
        }

        #endregion

        #region Public Methods

        public bool Equals(ModuleParseResult? other)
        {
            if (other is null)
            {
                return false;
            }

            if (ReferenceEquals(this, other))
            {
                return true;
            }

            return Equals(_module, other._module) &&
                Equals(_diagnostic, other._diagnostic);
        }

        public override bool Equals(object? obj)
        {
            return obj is ModuleParseResult other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = _module?.GetHashCode() ?? 0;
                hash = (hash * 397) ^ (_diagnostic?.GetHashCode() ?? 0);

                return hash;
            }
        }

        #endregion
    }

    internal sealed class ReferencedLibrariesResult : IEquatable<ReferencedLibrariesResult>
    {
        #region Fields

        public static readonly ReferencedLibrariesResult Empty = new(ImmutableArray<LibraryModel>.Empty);

        private readonly ImmutableArray<LibraryModel> _libraries;

        #endregion

        #region Properties

        public ImmutableArray<LibraryModel> Libraries => _libraries;

        #endregion

        #region Constructors

        public ReferencedLibrariesResult(ImmutableArray<LibraryModel> libraries)
        {
            _libraries = libraries;
        }

        #endregion

        #region Public Methods

        public bool Equals(ReferencedLibrariesResult? other)
        {
            if (other is null)
            {
                return false;
            }

            if (ReferenceEquals(this, other))
            {
                return true;
            }

            return _libraries.SequenceEqual(other._libraries);
        }

        public override bool Equals(object? obj)
        {
            return obj is ReferencedLibrariesResult other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = 17;

                for (int i = 0; i < _libraries.Length; i++)
                {
                    hash = (hash * 397) ^ _libraries[i].GetHashCode();
                }

                return hash;
            }
        }

        #endregion
    }

    internal sealed class SourceLocationInfo : IEquatable<SourceLocationInfo>
    {
        #region Fields

        public static readonly SourceLocationInfo None = new(string.Empty, default, default);

        private readonly string _filePath;
        private readonly LinePositionSpan _lineSpan;
        private readonly TextSpan _span;

        #endregion

        #region Properties

        public string FilePath => _filePath;

        public LinePositionSpan LineSpan => _lineSpan;

        public TextSpan Span => _span;

        #endregion

        #region Constructors

        public SourceLocationInfo(string filePath, TextSpan span, LinePositionSpan lineSpan)
        {
            _filePath = filePath;
            _span = span;
            _lineSpan = lineSpan;
        }

        #endregion

        #region Public Methods

        public static SourceLocationInfo FromLocation(Location location)
        {
            if (!location.IsInSource || location.SourceTree is null)
            {
                return None;
            }

            return new SourceLocationInfo(
                location.SourceTree.FilePath,
                location.SourceSpan,
                location.GetLineSpan().Span);
        }

        public bool Equals(SourceLocationInfo? other)
        {
            if (other is null)
            {
                return false;
            }

            if (ReferenceEquals(this, other))
            {
                return true;
            }

            return string.Equals(_filePath, other._filePath, StringComparison.Ordinal) &&
                _span.Equals(other._span) &&
                _lineSpan.Equals(other._lineSpan);
        }

        public override bool Equals(object? obj)
        {
            return obj is SourceLocationInfo other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = StringComparer.Ordinal.GetHashCode(_filePath);
                hash = (hash * 397) ^ _span.GetHashCode();
                hash = (hash * 397) ^ _lineSpan.GetHashCode();

                return hash;
            }
        }

        public Location ToLocation()
        {
            if (string.IsNullOrWhiteSpace(_filePath) && _span.IsEmpty)
            {
                return Location.None;
            }

            return Location.Create(_filePath, _span, _lineSpan);
        }

        #endregion
    }

    internal sealed class StubEntryModel : IEquatable<StubEntryModel>
    {
        #region Fields

        private readonly string _entryPoint;
        private readonly ushort _flags;
        private readonly SourceLocationInfo _location;
        private readonly string _methodName;
        private readonly uint _nid;
        private readonly int _o32ArgSlots;
        private readonly ushort _version;

        #endregion

        #region Properties

        public string EntryPoint => _entryPoint;

        public ushort Flags => _flags;

        public bool IsFromSource => !_location.Equals(SourceLocationInfo.None);

        public SourceLocationInfo Location => _location;

        public string MethodName => _methodName;

        public uint Nid => _nid;

        public int O32ArgSlots => _o32ArgSlots;

        public ushort Version => _version;

        #endregion

        #region Constructors

        public StubEntryModel(string methodName, string entryPoint, uint nid, ushort flags, ushort version, int o32ArgSlots, SourceLocationInfo location)
        {
            _methodName = methodName;
            _entryPoint = entryPoint;
            _nid = nid;
            _flags = flags;
            _version = version;
            _o32ArgSlots = o32ArgSlots;
            _location = location;
        }

        #endregion

        #region Public Methods

        public bool Equals(StubEntryModel? other)
        {
            if (other is null)
            {
                return false;
            }

            if (ReferenceEquals(this, other))
            {
                return true;
            }

            return _nid == other._nid &&
                _flags == other._flags &&
                _version == other._version &&
                _o32ArgSlots == other._o32ArgSlots &&
                string.Equals(_methodName, other._methodName, StringComparison.Ordinal) &&
                string.Equals(_entryPoint, other._entryPoint, StringComparison.Ordinal) &&
                _location.Equals(other._location);
        }

        public override bool Equals(object? obj)
        {
            return obj is StubEntryModel other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = StringComparer.Ordinal.GetHashCode(_methodName);
                hash = (hash * 397) ^ StringComparer.Ordinal.GetHashCode(_entryPoint);
                hash = (hash * 397) ^ (int)_nid;
                hash = (hash * 397) ^ _flags;
                hash = (hash * 397) ^ _version;
                hash = (hash * 397) ^ _o32ArgSlots;

                return hash;
            }
        }

        #endregion
    }
}
