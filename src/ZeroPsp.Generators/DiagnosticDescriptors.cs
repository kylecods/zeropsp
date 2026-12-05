using Microsoft.CodeAnalysis;

namespace ZeroPsp.Generators
{
    /// <summary>
    /// Defines Roslyn diagnostic descriptors emitted by <see cref="PspSdkGenerator"/>.
    /// </summary>
    /// <remarks>
    /// Covers <c>ZPSP001</c> through <c>ZPSP007</c> for module, library, import, and entry point validation.
    /// </remarks>
    internal static class DiagnosticDescriptors
    {
        #region Fields

        public static readonly DiagnosticDescriptor DuplicateNid = new(
            id: "ZPSP003",
            title: "Duplicate PSP NID",
            messageFormat: "Duplicate PSP import NID 0x{0:X8} in library '{1}'",
            category: Category,
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        public static readonly DiagnosticDescriptor InvalidEntryPoint = new(
            id: "ZPSP006",
            title: "Invalid PSP entry point class",
            messageFormat: "Class '{0}' annotated with [PspEntryPoint] {1}",
            category: Category,
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        public static readonly DiagnosticDescriptor InvalidImportMethod = new(
            id: "ZPSP004",
            title: "Invalid PSP import method",
            messageFormat: "Invalid [PspImport] on method '{0}': {1}",
            category: Category,
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        public static readonly DiagnosticDescriptor InvalidLibraryClass = new(
            id: "ZPSP005",
            title: "Invalid PSP library class",
            messageFormat: "Class '{0}' must be a non-generic top-level partial class annotated with [PspLibrary]",
            category: Category,
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        public static readonly DiagnosticDescriptor InvalidLibraryName = new(
            id: "ZPSP002",
            title: "Invalid PSP library name",
            messageFormat: "PSP library name '{0}' is invalid; it must be non-whitespace printable ASCII without spaces",
            category: Category,
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        public static readonly DiagnosticDescriptor InvalidModuleName = new(
            id: "ZPSP001",
            title: "Invalid PSP module name",
            messageFormat: "PSP module name '{0}' is invalid; it must be non-whitespace ASCII and at most 27 bytes",
            category: Category,
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        public static readonly DiagnosticDescriptor MultipleEntryPoints = new(
            id: "ZPSP007",
            title: "Multiple PSP entry points",
            messageFormat: "Multiple classes are annotated with [PspEntryPoint]; only one application entry point is allowed, found '{0}'",
            category: Category,
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        private const string Category = "ZeroPsp.Generators";

        #endregion
    }
}
