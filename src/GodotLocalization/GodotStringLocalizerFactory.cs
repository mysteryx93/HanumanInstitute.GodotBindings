using Microsoft.Extensions.Localization;

namespace HanumanInstitute.GodotLocalization;

/// <summary>
/// Supplies Godot's translations to code that receives an IStringLocalizer for a type, such as a model shared with other platforms.
/// Register it as IStringLocalizerFactory, and StringLocalizer as the open generic IStringLocalizer.
/// </summary>
/// <param name="domain">The translation domain to read, or null for the main one.</param>
/// <remarks>Godot keeps all translations of a domain together, so every type receives the same localizer.</remarks>
public class GodotStringLocalizerFactory(StringName? domain = null) : IStringLocalizerFactory
{
    private readonly GodotStringLocalizer _localizer = new(domain);

    /// <inheritdoc />
    public IStringLocalizer Create(Type resourceSource) => _localizer;

    /// <inheritdoc />
    public IStringLocalizer Create(string baseName, string location) => _localizer;
}
