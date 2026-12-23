using System.ComponentModel;
using System.Windows.Input;

namespace HanumanInstitute.GodotBindings.Compiled;

/// <summary>
/// Runs a method of the model as a command, for a command binding that names a method.
/// The binding asks CanExecute again when a property that DependsOn names on the Can method changes,
/// so the command never raises CanExecuteChanged.
/// </summary>
/// <param name="execute">Calls the method with the command parameter.</param>
/// <param name="canExecute">Calls the Can method with the command parameter, or null when the method can always run.</param>
[EditorBrowsable(EditorBrowsableState.Never)]
public class MethodCommand(Action<object?> execute, Func<object?, bool>? canExecute = null) : ICommand
{
    /// <inheritdoc />
    public event EventHandler? CanExecuteChanged
    {
        add { }
        remove { }
    }

    /// <inheritdoc />
    public bool CanExecute(object? parameter) => canExecute?.Invoke(parameter) ?? true;

    /// <inheritdoc />
    public void Execute(object? parameter) => execute(parameter);

    /// <summary>
    /// Gets the command parameter as the type that the method takes.
    /// </summary>
    /// <param name="parameter">The command parameter.</param>
    /// <typeparam name="T">The type of the method's parameter.</typeparam>
    /// <returns>The parameter, or the default value when it is null.</returns>
    public static T Argument<T>(object? parameter) => parameter is T value ? value : default!;

    /// <summary>
    /// Waits for the task of a method, and reports its failure on the Godot thread, as an event handler would.
    /// </summary>
    /// <param name="task">The task that the method returned.</param>
    public static async void Observe(Task task) => await task;

    /// <summary>
    /// Waits for the task of a method, and reports its failure on the Godot thread, as an event handler would.
    /// </summary>
    /// <param name="task">The task that the method returned.</param>
    public static async void Observe(ValueTask task) => await task;

    /// <summary>
    /// Waits for the task of a method, and reports its failure on the Godot thread, as an event handler would.
    /// </summary>
    /// <param name="task">The task that the method returned.</param>
    /// <typeparam name="T">The result of the task, which the command discards.</typeparam>
    public static async void Observe<T>(ValueTask<T> task) => await task;
}
