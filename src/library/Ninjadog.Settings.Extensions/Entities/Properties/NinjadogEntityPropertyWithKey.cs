namespace Ninjadog.Settings.Extensions.Entities.Properties;

/// <summary>
/// Represents a Ninjadog entity property along with its key.
/// This record extends <see cref="NinjadogEntityProperty"/> by associating it with a specific key,
/// providing additional context and utility for template generation.
/// </summary>
/// <param name="Key">The key associated with the property.</param>
/// <param name="Property">The entity property.</param>
public sealed record NinjadogEntityPropertyWithKey(
    string Key, NinjadogEntityProperty Property)
    : NinjadogEntityProperty(Property)
{
    /// <summary>
    /// Gets the PascalCase version of the key, suitable for C# property names and SQL column names.
    /// </summary>
    public string PascalKey => Key.UppercaseFirst();
}
