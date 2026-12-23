namespace HanumanInstitute.GodotBindings.Generators;

// Carries a declaration error back to the attribute that introduced it.
internal class BindingDeclarationException(string message) : Exception(message);
