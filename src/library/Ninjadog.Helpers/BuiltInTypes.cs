namespace Ninjadog.Helpers;

/// <summary>
/// The .NET types a property can have, besides the enums of the configuration.
/// </summary>
public static class BuiltInTypes
{
    /// <summary>
    /// Finds the C# name of a configured type, whatever its casing.
    /// </summary>
    /// <param name="type">The configured type, such as "Int32" or "string".</param>
    /// <returns>The C# name, or <see langword="null"/> when the type is not built in.</returns>
    public static string? Find(string type)
    {
        return type.ToLowerInvariant() switch
        {
            "string" => "string",
            "int" or "int32" => "int",
            "long" or "int64" => "long",
            "float" or "single" => "float",
            "double" => "double",
            "decimal" => "decimal",
            "bool" or "boolean" => "bool",
            "guid" => "Guid",
            "datetime" => "DateTime",
            "datetimeoffset" => "DateTimeOffset",
            "dateonly" => "DateOnly",
            "timeonly" => "TimeOnly",
            "byte[]" => "byte[]",
            _ => null
        };
    }
}
