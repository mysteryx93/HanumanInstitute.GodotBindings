using Microsoft.CodeAnalysis.Text;

namespace HanumanInstitute.GodotBindings.Generators.Localization;

/// <summary>
/// The translations of a .po file, as Godot loads them: without the entries marked fuzzy, obsolete or left empty.
/// </summary>
internal class TranslationFile(string path, SourceText source)
{
    /// <summary>
    /// The translation of a text: one form, or one for each plural form of the language, with the line that declares it.
    /// </summary>
    internal class Entry(TextLine line)
    {
        internal TextLine Line { get; } = line;
        internal string? Context { get; set; }
        internal string? Text { get; set; }
        internal string? Plural { get; set; }
        internal List<string> Forms { get; } = [];
    }

    private readonly Dictionary<(string Text, string Context), Entry> _entries = [];

    internal string Path { get; } = path;
    internal SourceText Source { get; } = source;
    // The language that the header declares, or the file name without it.
    internal string Language { get; private set; } = System.IO.Path.GetFileNameWithoutExtension(path);

    /// <summary>
    /// Finds the translation of a text in its context, or null.
    /// </summary>
    internal Entry? Find(string text, string context) => _entries.TryGetValue((text, context), out var entry) ? entry : null;

    internal static TranslationFile Parse(string path, SourceText source)
    {
        var file = new TranslationFile(path, source);
        Entry? entry = null;
        // The field that a line with only a quoted text continues.
        var field = "";
        var fuzzy = false;
        foreach (var line in source.Lines)
        {
            var text = line.ToString().Trim();
            if (text.StartsWith("#", StringComparison.Ordinal))
            {
                if (text.StartsWith("#,", StringComparison.Ordinal) && text.Contains("fuzzy"))
                {
                    file.Add(entry, fuzzy);
                    entry = null;
                    fuzzy = true;
                }
                continue;
            }
            var quote = text.IndexOf('"');
            if (quote < 0 || text.Length < quote + 2 || text[text.Length - 1] != '"')
            {
                continue;
            }
            var value = Unescape(text.Substring(quote + 1, text.Length - quote - 2));
            if (quote > 0)
            {
                field = text.Substring(0, quote).Trim();
                if (field == "msgctxt" || field == "msgid" && entry?.Text != null)
                {
                    var starts = entry != null;
                    file.Add(entry, fuzzy);
                    entry = null;
                    fuzzy = fuzzy && !starts;
                }
                entry ??= new(line);
                if (field.StartsWith("msgstr", StringComparison.Ordinal))
                {
                    entry.Forms.Add("");
                }
            }
            if (entry == null)
            {
                continue;
            }
            switch (field)
            {
                case "msgctxt": entry.Context += value; break;
                case "msgid": entry.Text += value; break;
                case "msgid_plural": entry.Plural += value; break;
                default:
                    if (entry.Forms.Count > 0)
                    {
                        entry.Forms[entry.Forms.Count - 1] += value;
                    }
                    break;
            }
        }
        file.Add(entry, fuzzy);
        return file;
    }

    private void Add(Entry? entry, bool fuzzy)
    {
        if (entry?.Text == "" && entry.Context == null)
        {
            var language = entry.Forms.SelectMany(x => x.Split('\n')).FirstOrDefault(x => x.StartsWith("Language:", StringComparison.OrdinalIgnoreCase));
            if (language?.Substring("Language:".Length).Trim() is { Length: > 0 } name)
            {
                Language = name;
            }
        }
        else if (!fuzzy && entry?.Text != null && entry.Forms.Count > 0 && entry.Forms.All(x => x.Length > 0))
        {
            _entries[(entry.Text, entry.Context ?? "")] = entry;
        }
    }

    private static string Unescape(string text)
    {
        var result = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            result.Append(text[i] != '\\' || i == text.Length - 1 ? text[i] : text[++i] switch
            {
                'n' => '\n',
                't' => '\t',
                'r' => '\r',
                var x => x
            });
        }
        return result.ToString();
    }
}
