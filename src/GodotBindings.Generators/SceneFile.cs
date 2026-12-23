using System.IO;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis.Text;

namespace HanumanInstitute.GodotBindings.Generators;

/// <summary>
/// The nodes and binding metadata of one scene, read from its text alone.
/// </summary>
internal class SceneFile(string path, SourceText source)
{
    private const string Prefix = "metadata/data_";
    // The extension of GDScript files, which also stands for a script without a file.
    internal const string GDScript = ".gd";
    private static readonly Regex s_headerField = new(@"\b(name|parent|type|path|id)=""([^""]*)""");
    private static readonly Regex s_reference = new(@"ExtResource\(\s*""([^""]+)""\s*\)");
    private readonly Dictionary<string, Node> _nodes = new(StringComparer.Ordinal);

    /// <summary>
    /// A node declared in the scene. A node that only overrides an inherited one has no type of its own.
    /// </summary>
    internal class Node(string path, string type)
    {
        internal string Path { get; } = path;
        internal string Type { get; } = type;
        internal string? Override { get; set; }
        internal string? Instance { get; set; }
        internal string? Script { get; set; }
        internal TextLine Line { get; set; }
        // The properties that hold a text or true, with the names that Godot gives them.
        internal Dictionary<string, string> Properties { get; } = new(StringComparer.Ordinal);
    }

    /// <summary>
    /// One metadata declaration, with the file and line that diagnostics point to.
    /// </summary>
    internal class Binding(SceneFile scene, string nodePath, string key, string value, TextLine line)
    {
        internal SceneFile Scene { get; } = scene;
        internal string NodePath { get; } = nodePath;
        internal string Key { get; } = key;
        internal string Value { get; } = value;
        internal TextLine Line { get; } = line;
    }

    internal string Path { get; } = path;
    internal SourceText Source { get; } = source;
    internal IEnumerable<Node> Nodes => _nodes.Values;
    internal List<Binding> Bindings { get; } = [];
    // Metadata that has the prefix of bindings and another name, which can belong to the game or to an add-on.
    internal List<Binding> Unknown { get; } = [];
    internal bool HasBindings { get; private set; }
    internal string? ModelName { get; private set; }
    // The type of the model around the one of the scene, from data_parent.
    internal string? ParentName { get; private set; }
    internal TextLine ModelLine { get; private set; }
    internal (TextLine Line, string Message)? Error { get; private set; }

    /// <summary>
    /// Gets the file of the scene that this one inherits, or null.
    /// </summary>
    internal string? Inherited => Find(".")?.Instance;

    /// <summary>
    /// Finds a node declared or overridden in this scene.
    /// </summary>
    internal Node? Find(string nodePath) => _nodes.TryGetValue(nodePath, out var node) ? node : null;

    /// <summary>
    /// Reads node headers, scripts and binding metadata. Property values that span several lines are skipped whole.
    /// </summary>
    internal static SceneFile Parse(string path, SourceText source, string directory)
    {
        var scene = new SceneFile(path, source);
        var resources = new Dictionary<string, string>();
        var location = source.Lines[0];
        Node? node = null;
        var nesting = 0;
        var quoted = false;
        // The property that the lines below continue, and its value so far.
        string? property = null;
        var value = new StringBuilder();
        try
        {
            foreach (var line in source.Lines)
            {
                var text = line.ToString().Trim();
                var continues = quoted || nesting > 0;
                if (!continues && text.StartsWith(";", StringComparison.Ordinal))
                {
                    continue;
                }
                Scan(text, ref nesting, ref quoted);
                if (continues)
                {
                    if (property != null)
                    {
                        value.Append('\n').Append(line.ToString());
                        EndProperty();
                    }
                    continue;
                }
                if (text.StartsWith("[", StringComparison.Ordinal))
                {
                    node = null;
                    if (text.StartsWith("[ext_resource ", StringComparison.Ordinal))
                    {
                        var resource = Fields(text);
                        if (resource.TryGetValue("id", out var id) && resource.TryGetValue("path", out var target)
                                                                   && target.StartsWith("res://", StringComparison.Ordinal))
                        {
                            resources[id] = ResourceFile(target, directory);
                        }
                    }
                    else if (text.StartsWith("[node ", StringComparison.Ordinal))
                    {
                        location = line;
                        node = ReadNode(text);
                        node.Line = line;
                        scene._nodes[node.Path] = node;
                    }
                    continue;
                }
                if (node != null && text.StartsWith("script", StringComparison.Ordinal) && text.Split('=')[0].TrimEnd() == "script")
                {
                    // A script inside the scene has no file, and can only be in GDScript.
                    node.Script = text.Contains("SubResource(") ? GDScript : Reference(text);
                }
                if (text.StartsWith(Prefix, StringComparison.Ordinal))
                {
                    if (node != null && Key(text) is var key && !IsBinding(key))
                    {
                        scene.Unknown.Add(new(scene, node.Path, key, "", line));
                        continue;
                    }
                    scene.HasBindings = true;
                    location = line;
                    if (quoted || nesting > 0)
                    {
                        throw new BindingDeclarationException("Keep binding metadata on one line.");
                    }
                    scene.ReadBinding(node, text, line);
                }
                else if (node != null && text.IndexOf('=') is var equals && equals > 0 && !text.StartsWith("metadata/", StringComparison.Ordinal))
                {
                    property = text.Substring(0, equals).TrimEnd();
                    value.Clear().Append(line.ToString().Substring(line.ToString().IndexOf('=') + 1).TrimStart());
                    EndProperty();
                }
            }
            if (scene.ModelName == null)
            {
                scene.ModelLine = location;
            }
        }
        catch (BindingDeclarationException error)
        {
            scene.Error = (location, error.Message);
        }
        return scene;

        // Keeps a complete value that is a text or true.
        void EndProperty()
        {
            if (quoted || nesting > 0)
            {
                return;
            }
            var text = value.ToString().TrimEnd();
            if (text == "true" || text.Length > 1 && text[0] == '"' && text[text.Length - 1] == '"')
            {
                node!.Properties[property!] = text == "true" ? text : Unquote(text) ?? "";
            }
            property = null;
        }

        Node ReadNode(string header)
        {
            var fields = Fields(header);
            if (!fields.TryGetValue("name", out var name))
            {
                throw new BindingDeclarationException("A scene node requires a name.");
            }
            var nodePath = fields.TryGetValue("parent", out var parent) ? (parent == "." ? "" : parent + "/") + name : ".";
            return new(nodePath, fields.TryGetValue("type", out var type) ? "Godot." + type : "")
            {
                Instance = header.Contains("instance=") ? Reference(header) : null
            };
        }

        string? Reference(string declaration)
        {
            var match = s_reference.Match(declaration);
            return match.Success && resources.TryGetValue(match.Groups[1].Value, out var resource) ? resource : null;
        }
    }

    /// <summary>
    /// Maps a res:// path to its file in the project directory.
    /// </summary>
    internal static string ResourceFile(string resource, string directory) =>
        System.IO.Path.Combine(directory, resource.Substring("res://".Length).Replace('/', System.IO.Path.DirectorySeparatorChar));

    private static Dictionary<string, string> Fields(string header) =>
        s_headerField.Matches(header).Cast<Match>().GroupBy(m => m.Groups[1].Value).ToDictionary(x => x.Key, x => x.Last().Groups[2].Value);

    // Follows strings and brackets, so a line of text such as "[b]Help[/b]" inside a property is not read as a section.
    private static void Scan(string text, ref int nesting, ref bool quoted)
    {
        for (var i = 0; i < text.Length; i++)
        {
            switch (text[i])
            {
                case '\\' when quoted: i++; break;
                case '"': quoted = !quoted; break;
                case '[' or '(' or '{' when !quoted: nesting++; break;
                case ']' or ')' or '}' when !quoted: nesting--; break;
            }
        }
    }

    // The name of a metadata line, without the prefix.
    private static string Key(string text) => text.Substring(Prefix.Length).Split('=')[0].Trim();

    private static bool IsBinding(string key) =>
        key is "bind" or "command" or "items" or "content" or "errors" or "context" or "type" or "parent" or "node_type" ||
        key.StartsWith("bind_", StringComparison.Ordinal) || key.StartsWith("command_", StringComparison.Ordinal);

    // Reads a quoted text, or null when an escape in it is invalid.
    private static string? Unquote(string value)
    {
        try
        {
            return Regex.Unescape(value.Substring(1, value.Length - 2));
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private void ReadBinding(Node? node, string text, TextLine line)
    {
        var separator = text.IndexOf('=');
        if (node == null || separator < 0)
        {
            throw new BindingDeclarationException("Place binding metadata on a scene node.");
        }
        var key = Key(text);
        var value = text.Substring(separator + 1).Trim();
        if (value.Length >= 2 && value[0] == '"' && value[value.Length - 1] == '"')
        {
            value = Unquote(value) ?? throw new BindingDeclarationException("Invalid escape in binding metadata.");
        }
        switch (key)
        {
            case "type" when node.Path == ".":
                ModelName = value;
                ModelLine = line;
                break;
            case "parent" when node.Path == ".":
                ParentName = value;
                break;
            case "node_type": node.Override = value; break;
            default: Bindings.Add(new(this, node.Path, key, value, line)); break;
        }
    }
}
