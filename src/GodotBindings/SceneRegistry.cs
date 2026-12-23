using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace HanumanInstitute.GodotBindings;

/// <summary>
/// Finds the scene that displays a model, among those that declare its type in the projects that have loaded.
/// </summary>
public static class SceneRegistry
{
    // Holds types weakly, so that an unloaded mod releases its own.
    private static readonly ConditionalWeakTable<Type, Registration> s_models = new();

    /// <summary>
    /// Registers a scene that declares its model. Generated code calls it when a project loads.
    /// </summary>
    /// <param name="model">The type of the model.</param>
    /// <param name="scene">The scene that displays it.</param>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public static void Register(Type model, SceneBinding scene) => s_models.GetOrCreateValue(model).Add(scene);

    /// <summary>
    /// Chooses the scene of a model that several scenes declare, in place of the one chosen before.
    /// It has no effect while the scene declares another model.
    /// </summary>
    /// <param name="model">The type of the model.</param>
    /// <param name="path">The path of the scene, such as res://EditView.tscn. The scene can register later.</param>
    /// <exception cref="ArgumentNullException">The model or the path is null.</exception>
    public static void SetDefault(Type model, string path)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(path);
        s_models.GetOrCreateValue(model).AddDefault(path);
    }

    /// <summary>
    /// Finds the scene of a model, or else that of the nearest of its base types.
    /// </summary>
    /// <param name="model">The type of the model.</param>
    /// <returns>The scene, or null when no scene declares the model.</returns>
    /// <exception cref="InvalidOperationException">Several scenes declare the model, and none is its default.</exception>
    public static SceneBinding? Find(Type model)
    {
        ArgumentNullException.ThrowIfNull(model);
        for (var type = model; type != null; type = type.BaseType)
        {
            if (s_models.TryGetValue(type, out var registration) && registration.Choose() is { Length: > 0 } scenes)
            {
                return scenes.Length == 1 ? scenes[0] : throw new InvalidOperationException(
                    $"Several scenes display {type.FullName}: {string.Join(", ", scenes.Select(x => x.Path))}. " +
                    "Name one in the binding, or choose the default with SceneRegistry.SetDefault.");
            }
        }
        return null;
    }

    // The scenes of a model, and the paths chosen as its default, the last one first. A project can load on another thread.
    private class Registration
    {
        private readonly Dictionary<string, SceneBinding> _scenes = new(StringComparer.Ordinal);
        private readonly List<string> _defaults = [];

        internal void Add(SceneBinding scene)
        {
            lock (_scenes)
            {
                _scenes.TryAdd(scene.Path, scene);
            }
        }

        internal void AddDefault(string path)
        {
            lock (_scenes)
            {
                _defaults.Remove(path);
                _defaults.Insert(0, path);
            }
        }

        // The last default that is a scene of the model, or else all its scenes.
        internal SceneBinding[] Choose()
        {
            lock (_scenes)
            {
                return _defaults.Find(_scenes.ContainsKey) is { } path ? [_scenes[path]] : _scenes.Values.ToArray();
            }
        }
    }
}
