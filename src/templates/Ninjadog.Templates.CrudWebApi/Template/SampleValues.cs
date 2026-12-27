using System.Globalization;
using System.Text.RegularExpressions;

namespace Ninjadog.Templates.CrudWebAPI.Template;

/// <summary>
/// Produces sample values that respect the validation rules of a property,
/// for the generated integration tests and .http file.
/// </summary>
internal static partial class SampleValues
{
    /// <summary>
    /// A longer sample is not written: it would fill the generated files, or the memory.
    /// </summary>
    private const int MaxTextLength = 10_000;

    /// <summary>
    /// Returns the value as C# and as JSON, or null when no value matching the pattern could be found.
    /// </summary>
    internal static (string CSharp, string Json)? Get(NinjadogEntityPropertyWithKey p, bool updated = false)
    {
        switch (CSharp.TypeName(p.Type))
        {
            case "string":
                var text = GetText(p, updated);
                return text is null ? null : (CSharp.Literal(text), CSharp.Json(text));
            case "int":
                return Number(p, updated ? 42 : 1, string.Empty);
            case "long":
                return Number(p, updated ? 42 : 1, "L");
            case "float":
                return Number(p, updated ? 2.5m : 1.5m, "f");
            case "double":
                return Number(p, updated ? 2.5m : 1.5m, "d");
            case "decimal":
                return Number(p, updated ? 99.99m : 19.99m, "m");
            case "bool":
                return updated ? ("true", "true") : ("false", "false");
            case "Guid":
                var guid = updated ? "22222222-2222-2222-2222-222222222222" : "11111111-1111-1111-1111-111111111111";
                return ($"new Guid(\"{guid}\")", $"\"{guid}\"");
            case "DateTime":
                return updated
                    ? ("new DateTime(2031, 12, 31, 23, 59, 58, DateTimeKind.Utc)", "\"2031-12-31T23:59:58Z\"")
                    : ("new DateTime(2030, 1, 2, 3, 4, 5, DateTimeKind.Utc)", "\"2030-01-02T03:04:05Z\"");
            case "DateTimeOffset":
                return updated
                    ? ("new DateTimeOffset(2031, 12, 31, 23, 59, 58, TimeSpan.Zero)", "\"2031-12-31T23:59:58+00:00\"")
                    : ("new DateTimeOffset(2030, 1, 2, 3, 4, 5, TimeSpan.Zero)", "\"2030-01-02T03:04:05+00:00\"");
            case "DateOnly":
                return updated ? ("new DateOnly(2031, 12, 31)", "\"2031-12-31\"") : ("new DateOnly(2030, 1, 2)", "\"2030-01-02\"");
            case "TimeOnly":
                return updated ? ("new TimeOnly(23, 59, 58)", "\"23:59:58\"") : ("new TimeOnly(3, 4, 5)", "\"03:04:05\"");
            case "byte[]":
                return updated ? ("new byte[] { 4, 5, 6 }", "\"BAUG\"") : ("new byte[] { 1, 2, 3 }", "\"AQID\"");
            default:
                return ($"default({CSharp.TypeName(p.Type)})", "0");
        }
    }

    private static (string CSharp, string Json) Number(NinjadogEntityPropertyWithKey p, decimal value, string suffix)
    {
        value = p.Min > value ? p.Min.Value : value;
        value = p.Max < value ? p.Max.Value : value;
        var text = value.ToString(CultureInfo.InvariantCulture);
        return (text + suffix, text);
    }

    private static string? GetText(NinjadogEntityPropertyWithKey p, bool updated)
    {
        var text = updated ? $"Updated {p.PascalKey}" : $"Test {p.PascalKey}";

        if (p.Pattern is not null)
        {
            string[] candidates = [RegexSample.Create(p.Pattern, p.MinLength ?? 0), RegexSample.Create(p.Pattern, 0), "test@example.com", "https://example.com"];
            return candidates.FirstOrDefault(c => IsValid(p, c));
        }

        if (p.MinLength > MaxTextLength)
        {
            return null;
        }

        text = text.PadRight(p.MinLength ?? 0, 'x');
        return p.MaxLength < text.Length ? text[..p.MaxLength.Value] : text;
    }

    private static bool IsValid(NinjadogEntityPropertyWithKey p, string value)
    {
        try
        {
            return !(p.IsKey && value.Contains('/'))
                && value.Length >= (p.MinLength ?? 0)
                && value.Length <= (p.MaxLength ?? int.MaxValue)
                && !((p.Required || p.IsKey) && string.IsNullOrWhiteSpace(value))
                && Regex.IsMatch(value, p.Pattern!, RegexOptions.None, TimeSpan.FromSeconds(1));
        }
        catch (Exception ex) when (ex is ArgumentException or RegexMatchTimeoutException)
        {
            return false;
        }
    }

    /// <summary>
    /// Writes one string for the common subset of regular expressions: literals, classes, groups,
    /// alternations and quantifiers. Anything else gives an empty string, and the caller checks the result.
    /// </summary>
    private sealed partial class RegexSample(string pattern, int minLength)
    {
        private const int MaxDepth = 50;
        private const string Preferred = "a1A0bBcC23456789deDE-_. @#+/";
        private int _index;
        private int _depth;

        internal static string Create(string pattern, int minLength)
        {
            try
            {
                return new RegexSample(pattern, minLength).Alternation();
            }
            catch (Exception)
            {
                // Whatever the parser does not know. The pattern is valid: only the sample is missing.
                return string.Empty;
            }
        }

        /// <summary>
        /// (?: and (?> and (?&lt;name>.
        /// </summary>
        [GeneratedRegex(@"\G\?(:|>|<[A-Za-z_]\w*>)")]
        private static partial Regex GroupOptionsRegex();

        private static string FirstMatch(string atom)
        {
            var regex = new Regex($"^{atom}$", RegexOptions.None, TimeSpan.FromSeconds(1));
            var printable = Enumerable.Range(' ', '~' - ' ' + 1).Select(c => (char)c);
            return Preferred.Concat(printable).First(c => regex.IsMatch(c.ToString())).ToString();
        }

        private string Alternation()
        {
            string? first = null;
            var current = string.Empty;

            while (_index < pattern.Length && pattern[_index] != ')')
            {
                if (pattern[_index] == '|')
                {
                    _index++;
                    first ??= current;
                    current = string.Empty;
                    continue;
                }

                var atom = Atom();
                var count = Quantifier();
                if (current.Length + (atom.Length * count) > MaxTextLength)
                {
                    throw new NotSupportedException("The sample is too long.");
                }

                current += string.Concat(Enumerable.Repeat(atom, count));
            }

            return first ?? current;
        }

        private string Atom()
        {
            var start = _index;

            switch (pattern[_index++])
            {
                case '^' or '$':
                    return string.Empty;
                case '(':
                    // Lookarounds, options and conditions are not supported. Neither is deep nesting: a stack overflow ends the process.
                    var options = GroupOptionsRegex().Match(pattern, _index);
                    if ((pattern[_index] == '?' && !options.Success) || ++_depth > MaxDepth)
                    {
                        throw new NotSupportedException("The group is not supported.");
                    }

                    _index += options.Length;
                    var group = Alternation();
                    _depth--;
                    _index++;
                    return group;
                case '[':
                    _index += pattern[_index] == '^' ? 1 : 0;
                    do
                    {
                        _index += pattern[_index] == '\\' ? 2 : 1;
                    }
                    while (pattern[_index] != ']');
                    _index++;
                    return FirstMatch(pattern[start.._index]);
                case '\\':
                    _index++;
                    return pattern[start + 1] is 'b' or 'A' or 'z' or 'Z' ? string.Empty : FirstMatch(pattern[start.._index]);
                case '.':
                    return "a";
                default:
                    return pattern[start].ToString();
            }
        }

        private int Quantifier()
        {
            if (_index >= pattern.Length)
            {
                return 1;
            }

            var count = 1;

            switch (pattern[_index])
            {
                case '*' or '+':
                    // Long enough for the minLength rule; one character otherwise.
                    count = Math.Min(Math.Max(1, minLength), 1000);
                    _index++;
                    break;
                case '?':
                    _index++;
                    break;
                case '{':
                    var end = pattern.IndexOf('}', _index);
                    var bounds = pattern[(_index + 1)..end].Split(',');
                    var min = int.Parse(bounds[0], CultureInfo.InvariantCulture);
                    var max = bounds.Length == 1
                        ? min
                        : bounds[1].Length == 0 ? 1000 : int.Parse(bounds[1], CultureInfo.InvariantCulture);
                    count = Math.Min(Math.Max(Math.Max(min, 1), minLength), Math.Min(max, 1000));
                    _index = end + 1;
                    break;
                default:
                    return 1;
            }

            // Lazy and possessive markers do not change the sample.
            _index += _index < pattern.Length && pattern[_index] is '?' or '+' ? 1 : 0;
            return count;
        }
    }
}
