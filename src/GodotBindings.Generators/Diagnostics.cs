namespace HanumanInstitute.GodotBindings.Generators;

// The errors and warnings of the build.
internal static class Diagnostics
{
    internal static readonly DiagnosticDescriptor Invalid = Describe("GDB001", "Invalid binding", DiagnosticSeverity.Error);
    internal static readonly DiagnosticDescriptor Unbound = Describe("GDB002", "Nested scene without a model", DiagnosticSeverity.Warning);
    internal static readonly DiagnosticDescriptor Untranslated = Describe("GDB003", "Format without a translation", DiagnosticSeverity.Warning);
    internal static readonly DiagnosticDescriptor Mistranslated = Describe("GDB004", "Translation that can't place its values", DiagnosticSeverity.Warning);
    internal static readonly DiagnosticDescriptor Unknown = Describe("GDB005", "Unknown data metadata", DiagnosticSeverity.Warning);
    internal static readonly DiagnosticDescriptor Unreached = Describe("GDB006", "Items that find no scene", DiagnosticSeverity.Warning);

    private static DiagnosticDescriptor Describe(string id, string title, DiagnosticSeverity severity) =>
        new(id, title, "{0}", "GodotBindings", severity, true);
}
