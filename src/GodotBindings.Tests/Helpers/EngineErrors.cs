using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace HanumanInstitute.GodotBindings.Tests;

/// <summary>Collects the errors the engine reports, from any thread. A check declares those it causes on purpose while it runs, and any other fails the suite.</summary>
public partial class EngineErrors : Logger
{
    private static readonly ConcurrentDictionary<Expectation, string> s_expected = new();
    private readonly ConcurrentQueue<string> _errors = new();
    private readonly ConcurrentQueue<string> _unexpected = new();
    private readonly ConcurrentQueue<string> _warnings = new();

    /// <summary>Gets the errors reported since the last call to Clear.</summary>
    public IReadOnlyList<string> Errors => _errors.ToArray();

    /// <summary>Gets the warnings.</summary>
    public IReadOnlyList<string> Warnings => _warnings.ToArray();

    /// <summary>Gets the errors that no check expected when they occurred.</summary>
    public IReadOnlyList<string> Unexpected => _unexpected.ToArray();

    /// <summary>Declares a text of the errors that a check causes on purpose, until the result is disposed.</summary>
    public static IDisposable Expect(string text)
    {
        var expectation = new Expectation();
        s_expected[expectation] = text;
        return expectation;
    }

    /// <summary>Forgets the reported errors.</summary>
    public void Clear()
    {
        _errors.Clear();
        _unexpected.Clear();
    }

    public override void _LogError(string function, string file, int line, string code, string rationale, bool editorNotify, int errorType,
        global::Godot.Collections.Array<ScriptBacktrace> scriptBacktraces)
    {
        var text = $"{rationale} {code} at {file}:{line}";
        if (errorType == (int)ErrorType.Warning)
        {
            _warnings.Enqueue(text);
            return;
        }
        Add(text);
    }

    private void Add(string error)
    {
        _errors.Enqueue(error);
        if (!s_expected.Values.Any(x => error.Contains(x, StringComparison.Ordinal)))
        {
            _unexpected.Enqueue(error);
        }
    }

    private class Expectation : IDisposable
    {
        public void Dispose() => s_expected.TryRemove(this, out _);
    }
}
