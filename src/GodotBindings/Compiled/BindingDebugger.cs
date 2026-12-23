using GodotArray = Godot.Collections.Array;

namespace HanumanInstitute.GodotBindings.Compiled;

// Sends the running bindings to the debugger of the editor while its Bindings tab is open.
internal static class BindingDebugger
{
    private const string Prefix = "godot_bindings";
    // Seconds between two lists.
    private const double Interval = .5;
    private static bool s_started;
    private static bool s_watching;
    private static bool s_waiting;

    // Waits for the editor to ask, in a game that it runs. The editor learns that the game listens, as a request sent before is lost.
    internal static void Start()
    {
        if (s_started)
        {
            return;
        }
        s_started = true;
        if (EngineDebugger.IsActive() && !EngineDebugger.HasCapture(Prefix))
        {
            EngineDebugger.RegisterMessageCapture(Prefix, Callable.From<string, GodotArray, bool>(Receive));
            EngineDebugger.SendMessage(Prefix + ":ready", []);
        }
    }

    // Starts or stops the lists. Godot removes the prefix of the message.
    private static bool Receive(string message, GodotArray data)
    {
        if (message != "watch")
        {
            return false;
        }
        s_watching = data.Count > 0 && data[0].AsBool();
        if (s_watching && !s_waiting)
        {
            Send();
        }
        return true;
    }

    private static void Send()
    {
        s_waiting = false;
        if (!s_watching)
        {
            return;
        }
        var list = new GodotArray();
        foreach (var x in BindingWatch.Read())
        {
            list.Add(new GodotArray { x.Node, x.Name, x.Declaration, x.Value, x.State });
        }
        EngineDebugger.SendMessage(Prefix + ":state", list);
        if (Engine.GetMainLoop() is SceneTree tree)
        {
            s_waiting = true;
            tree.CreateTimer(Interval, true, false, true).Timeout += Send;
        }
    }
}
