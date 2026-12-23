using Microsoft.CodeAnalysis.Text;

namespace HanumanInstitute.GodotBindings.Generators.Localization;

// Where a project declares a text, for the warnings about it. The name tells the values that the text places.
internal class TextOrigin(string path, SourceText source, TextLine line, string name)
{
    internal string Path { get; } = path;
    internal SourceText Source { get; } = source;
    internal TextLine Line { get; } = line;
    internal string Name { get; } = name;
}
