namespace HanumanInstitute.GodotBindings.Generators;

/// <summary>
/// Splits a metadata declaration into its parts, such as "Coins | Format={0} coins".
/// </summary>
internal static class OptionText
{
    /// <summary>
    /// Splits a declaration at each | and trims each part. \| keeps a | in a value, and \\ keeps a \.
    /// </summary>
    /// <param name="declaration">The value of the metadata.</param>
    /// <returns>The parts, the first being the path or type.</returns>
    internal static string[] Split(string declaration)
    {
        var parts = new List<string>();
        var current = new StringBuilder();
        for (var i = 0; i < declaration.Length; i++)
        {
            var c = declaration[i];
            if (c == '\\' && i + 1 < declaration.Length && declaration[i + 1] is '|' or '\\')
            {
                current.Append(declaration[++i]);
            }
            else if (c == '|')
            {
                parts.Add(current.ToString().Trim());
                current.Clear();
            }
            else
            {
                current.Append(c);
            }
        }
        parts.Add(current.ToString().Trim());
        return parts.ToArray();
    }
}
