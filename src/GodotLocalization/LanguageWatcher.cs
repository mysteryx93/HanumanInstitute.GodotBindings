namespace HanumanInstitute.GodotLocalization;

// Receives Godot's notification of a change of the locale.
internal partial class LanguageWatcher : Node
{
    public override void _Notification(int what)
    {
        // Godot also sends it when the watcher enters the tree.
        if (what == NotificationTranslationChanged)
        {
            GodotLanguage.Refresh();
        }
    }
}
