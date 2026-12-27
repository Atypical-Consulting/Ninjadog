namespace Ninjadog.Helpers;

/// <summary>
/// The reserved C# keywords, which cannot be used as identifiers.
/// </summary>
public static class CSharpKeywords
{
    private static readonly HashSet<string> _keywords =
    [
        "abstract", "as", "await", "base", "bool", "break", "byte", "case", "catch", "char", "checked", "class", "const",
        "continue", "decimal", "default", "delegate", "do", "double", "else", "enum", "event", "explicit", "extern",
        "false", "finally", "fixed", "float", "for", "foreach", "goto", "if", "implicit", "in", "int", "interface",
        "internal", "is", "lock", "long", "namespace", "new", "null", "object", "operator", "out", "override",
        "params", "private", "protected", "public", "readonly", "ref", "return", "sbyte", "sealed", "short",
        "sizeof", "stackalloc", "static", "string", "struct", "switch", "this", "throw", "true", "try", "typeof",
        "uint", "ulong", "unchecked", "unsafe", "ushort", "using", "virtual", "void", "volatile", "while"
    ];

    /// <summary>
    /// Determines whether a name is a reserved C# keyword.
    /// </summary>
    /// <param name="name">The name to look up.</param>
    /// <returns><see langword="true"/> when the name is a keyword; otherwise, <see langword="false"/>.</returns>
    public static bool Contains(string name)
    {
        return _keywords.Contains(name);
    }
}
