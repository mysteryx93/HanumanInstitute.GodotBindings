namespace HanumanInstitute.GodotBindings.Tests;

/// <summary>An option whose text differs from its value.</summary>
public record DifficultyMode(Difficulty? Value, string Text)
{
    public override string ToString() => Text;
}
