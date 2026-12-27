using System.Net;
using System.Text;
using System.Text.Json;

namespace Ninjadog.Templates.CrudWebAPI.Template;

/// <summary>
/// Turns configuration values into source text, so that no template interpolates a raw string.
/// </summary>
internal static class CSharp
{
    /// <summary>
    /// Maps a configured type name (any alias, any casing) to its C# name.
    /// Unknown names are enums, which live in the Domain namespace.
    /// </summary>
    internal static string TypeName(string type)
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

            // Qualified on purpose: an enum named TaskStatus must not clash with the BCL one.
            _ => $"Domain.{type}"
        };
    }

    internal static bool IsEnum(string type)
    {
        return TypeName(type).StartsWith("Domain.", StringComparison.Ordinal);
    }

    internal static bool IsNumeric(string type)
    {
        return TypeName(type) is "int" or "long" or "float" or "double" or "decimal";
    }

    internal static bool IsReferenceType(string type)
    {
        return TypeName(type) is "string" or "byte[]";
    }

    /// <summary>
    /// Returns a quoted C# string literal.
    /// </summary>
    internal static string Literal(string value)
    {
        var sb = new StringBuilder("\"");

        foreach (var c in value)
        {
            sb.Append(c switch
            {
                '"' => "\\\"",
                '\\' => @"\\",
                '\n' => "\\n",
                '\r' => "\\r",
                '\t' => "\\t",

                // U+0085, U+2028 and U+2029 are line terminators for the compiler.
                _ when char.IsControl(c) || c is '\u2028' or '\u2029' => $"\\u{(int)c:X4}",
                _ => c.ToString()
            });
        }

        return sb.Append('"').ToString();
    }

    /// <summary>
    /// Returns a quoted JSON string, which is also a valid YAML double-quoted scalar.
    /// </summary>
    internal static string Json(string value)
    {
        return $"\"{JsonEncodedText.Encode(value, System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping)}\"";
    }

    internal static string Html(string value)
    {
        return WebUtility.HtmlEncode(value);
    }

    /// <summary>
    /// Returns a lowercase name that is valid as a Docker Compose service and as a database name.
    /// </summary>
    internal static string Slug(string value)
    {
        var chars = value.ToLowerInvariant().Select(c => char.IsAsciiLetterOrDigit(c) ? c : '_').ToArray();
        var slug = new string(chars).Trim('_');
        return slug.Length == 0 ? "app" : slug;
    }
}
