using Microsoft.CodeAnalysis.Text;

namespace HanumanInstitute.GodotBindings.Generators.Localization;

/// <summary>
/// Compares the texts that place values with the .po files of the project. A project without them isn't checked,
/// as its translations can be in another format or in another project.
/// </summary>
/// <param name="report">Receives each warning.</param>
/// <param name="files">The translations.</param>
/// <param name="missing">The warning of a text without a translation.</param>
/// <param name="mistranslated">The warning of a translation that can't place its values.</param>
internal class TranslationChecker(Action<Diagnostic> report, IEnumerable<TranslationFile> files, DiagnosticDescriptor missing, DiagnosticDescriptor mistranslated)
{
    // A game can split the texts of a language into several files.
    private readonly List<IGrouping<string, TranslationFile>> _languages =
        files.GroupBy(x => x.Language, StringComparer.OrdinalIgnoreCase).OrderBy(x => x.Key, StringComparer.Ordinal).ToList();
    // A scene that inherits another one compiles the same declaration, and several bindings can show the same text.
    private readonly HashSet<(string Path, int Start)> _reported = [];

    /// <summary>
    /// Reports the languages that don't translate a text, at the line that declares it, and the translations that can't place its values, at their own line.
    /// </summary>
    internal void Check(LocalizedFormat format, TextOrigin origin)
    {
        if (!HasText(format.Format) && (format.Plural == null || !HasText(format.Plural)))
        {
            return;
        }
        var languages = new List<string>();
        foreach (var language in _languages)
        {
            var found = false;
            foreach (var file in language)
            {
                if (file.Find(format.Format, format.Context) is not { } entry || format.Plural != null && entry.Plural == null)
                {
                    continue;
                }
                found = true;
                if (entry.Forms.FirstOrDefault(x => !LocalizedFormat.IsValid(x, format.Count)) is { } form)
                {
                    Report(mistranslated, file.Path, file.Source, entry.Line,
                        $"The translation '{form}' cannot place the values of {origin.Name}. It receives {{0}}{(format.Count > 1 ? $" to {{{format.Count - 1}}}" : " only")}.");
                }
            }
            if (!found)
            {
                languages.Add(language.Key);
            }
        }
        if (languages.Count > 0)
        {
            var context = format.Context.Length == 0 ? "" : $" in the context '{format.Context}'";
            Report(missing, origin.Path, origin.Source, origin.Line,
                $"No translation of '{format.Format}'{(format.Plural == null ? "" : " with its plural")}{context} for {string.Join(", ", languages)}.");
        }
    }

    private void Report(DiagnosticDescriptor descriptor, string path, SourceText source, TextLine line, string message)
    {
        if (_reported.Add((path, line.Start)))
        {
            report(Diagnostic.Create(descriptor, Location.Create(path, line.Span, source.Lines.GetLinePositionSpan(line.Span)), message));
        }
    }

    // Whether a format has words outside of its values. A number or a date alone follows the culture.
    private static bool HasText(string format)
    {
        var depth = 0;
        foreach (var x in format)
        {
            depth += x == '{' ? 1 : x == '}' ? -1 : 0;
            if (depth == 0 && char.IsLetter(x))
            {
                return true;
            }
        }
        return false;
    }
}
