using System.Linq;

namespace HanumanInstitute.GodotBindings.Compiled;

// Connects a signal that only the game knows, such as one of a GDScript script or of a native extension.
internal static class SignalListener
{
    // The most arguments of a signal that a callable of C# takes here.
    private const int MaxArguments = 6;

    // Calls the handler with the first argument of the signal, or Nil without one. Returns the action that disconnects it.
    // A node without the signal is reported once by a debug run, and its other bindings keep working.
    internal static Action Connect(Node node, string signal, Action<Variant> handle, in BindingDeclaration declaration)
    {
        var count = Arguments(node, signal);
        if (count is < 0 or > MaxArguments)
        {
            TargetPath.WarnOnce(node, declaration, count < 0 ? $"has no signal '{signal}'" : $"has a signal '{signal}' with more than {MaxArguments} arguments");
            return () => { };
        }
        var callable = count switch
        {
            0 => Callable.From(() => handle(default)),
            1 => Callable.From<Variant>(handle),
            2 => Callable.From<Variant, Variant>((x, _) => handle(x)),
            3 => Callable.From<Variant, Variant, Variant>((x, _, _) => handle(x)),
            4 => Callable.From<Variant, Variant, Variant, Variant>((x, _, _, _) => handle(x)),
            5 => Callable.From<Variant, Variant, Variant, Variant, Variant>((x, _, _, _, _) => handle(x)),
            _ => Callable.From<Variant, Variant, Variant, Variant, Variant, Variant>((x, _, _, _, _, _) => handle(x))
        };
        node.Connect(signal, callable);
        return () => node.Disconnect(signal, callable);
    }

    // The number of arguments of a signal, or -1 when the node doesn't have it.
    private static int Arguments(Node node, string signal) =>
        node.GetSignalList().FirstOrDefault(x => x["name"].AsString() == signal) is { } found ? found["args"].AsGodotArray().Count : -1;
}
