using System.Globalization;
using Ninjadog.Helpers;

namespace Ninjadog.Settings.Entities;

/// <summary>
/// Reads the cells of seed rows, which come from JSON (typed) or CSV (text).
/// </summary>
public static class SeedValues
{
    /// <summary>
    /// Gets the culture-independent text of a cell.
    /// </summary>
    /// <param name="value">The cell.</param>
    /// <returns>The text.</returns>
    public static string ToText(object value)
    {
        return Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
    }

    /// <summary>
    /// Gets a text that is the same for equal keys, however they are written.
    /// </summary>
    /// <param name="value">The cell, valid for the type.</param>
    /// <param name="type">The configured type of the key.</param>
    /// <returns>The text.</returns>
    public static string Normalize(object value, string type)
    {
        var text = ToText(value);
        return BuiltInTypes.Find(type) switch
        {
            "int" or "long" => long.Parse(text, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture),
            "Guid" => Guid.Parse(text).ToString(),
            _ => text
        };
    }

    /// <summary>
    /// Determines whether a cell can be read as a value of the property type.
    /// </summary>
    /// <param name="value">The cell.</param>
    /// <param name="type">The configured type.</param>
    /// <param name="enumValues">The members of the enum when the type is one.</param>
    /// <returns><see langword="true"/> when the seeder can insert the value.</returns>
    public static bool IsValid(object value, string type, IReadOnlyList<string>? enumValues)
    {
        var text = ToText(value);
        var culture = CultureInfo.InvariantCulture;

        return BuiltInTypes.Find(type) switch
        {
            "string" => true,
            "int" => int.TryParse(text, culture, out _),
            "long" => long.TryParse(text, culture, out _),
            "float" => float.TryParse(text, culture, out var number) && float.IsFinite(number),
            "double" => double.TryParse(text, culture, out var number) && double.IsFinite(number),
            "decimal" => decimal.TryParse(text, NumberStyles.Number, culture, out _),
            "bool" => text is "0" or "1" || bool.TryParse(text, out _),
            "Guid" => Guid.TryParse(text, out _),
            "DateTime" or "DateTimeOffset" => DateTimeOffset.TryParse(text, culture, DateTimeStyles.AssumeUniversal, out _),
            "DateOnly" => DateOnly.TryParse(text, culture, out _),
            "TimeOnly" => TimeOnly.TryParse(text, culture, out _),
            "byte[]" => Convert.TryFromBase64String(text, new byte[text.Length], out _),
            _ => enumValues?.Contains(text) == true
                || (int.TryParse(text, NumberStyles.None, culture, out var index) && index < enumValues?.Count)
        };
    }
}
