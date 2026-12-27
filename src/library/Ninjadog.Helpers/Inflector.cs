using System.Globalization;
using System.Text.RegularExpressions;

namespace Ninjadog.Helpers;

// see: https://github.com/srkirkland/Inflector/blob/master/Inflector/Inflector.cs
// adapted for .NET8 by Philippe Matray

/// <summary>
/// Provides methods for string manipulations commonly used in inflecting words between different cases.
/// This static class includes functionality for pluralization and various case conversions.
/// </summary>
public static partial class Inflector
{
    private static readonly List<InflectorRule> _plurals = [];
    private static readonly List<string> _uncountables = [];

    static Inflector()
    {
        AddPlural("$", "s");
        AddPlural("s$", "s");
        AddPlural("(ax|test)is$", "$1es");
        AddPlural("(octop|vir|alumn|fung)us$", "$1i");
        AddPlural("(alias|status)$", "$1es");
        AddPlural("(bu)s$", "$1ses");
        AddPlural("(buffal|tomat|volcan)o$", "$1oes");
        AddPlural("([ti])um$", "$1a");
        AddPlural("sis$", "ses");
        AddPlural("(?:([^f])fe|([lr])f)$", "$1$2ves");
        AddPlural("(hive)$", "$1s");
        AddPlural("([^aeiouy]|qu)y$", "$1ies");
        AddPlural("(x|ch|ss|sh)$", "$1es");
        AddPlural("(matr|vert|ind)ix|ex$", "$1ices");
        AddPlural("([m|l])ouse$", "$1ice");
        AddPlural("^(ox)$", "$1en");
        AddPlural("(quiz)$", "$1zes");

        AddIrregular("person", "people");
        AddIrregular("man", "men");
        AddIrregular("child", "children");
        AddIrregular("sex", "sexes");
        AddIrregular("move", "moves");
        AddIrregular("goose", "geese");
        AddIrregular("alumna", "alumnae");

        AddUncountable("equipment");
        AddUncountable("information");
        AddUncountable("rice");
        AddUncountable("money");
        AddUncountable("species");
        AddUncountable("series");
        AddUncountable("fish");
        AddUncountable("sheep");
        AddUncountable("deer");
        AddUncountable("aircraft");
    }

    /// <summary>
    /// Converts a word to its plural form.
    /// </summary>
    /// <param name="word">The word to be pluralized.</param>
    /// <returns>The plural form of the word.</returns>
    public static string Pluralize(this string word)
    {
        return ApplyRules(word)!;
    }

    /// <summary>
    /// Converts an underscored word to a human-readable form.
    /// </summary>
    /// <param name="lowercaseAndUnderscoredWord">The underscored word to be humanized.</param>
    /// <returns>The humanized form of the word.</returns>
    public static string Humanize(this string lowercaseAndUnderscoredWord)
    {
        return Capitalize(Regex.Replace(lowercaseAndUnderscoredWord, "_", " "));
    }

    /// <summary>
    /// Converts an underscored word to Pascal case.
    /// </summary>
    /// <param name="lowercaseAndUnderscoredWord">The underscored word to be Pascalized.</param>
    /// <returns>The Pascal case form of the word.</returns>
    public static string Pascalize(this string lowercaseAndUnderscoredWord)
    {
        return Regex.Replace(
            lowercaseAndUnderscoredWord,
            "(?:^|_)(.)",
            match => match.Groups[1].Value.ToUpperInvariant());
    }

    /// <summary>
    /// Converts an underscored word to camel case.
    /// </summary>
    /// <param name="lowercaseAndUnderscoredWord">The underscored word to be camelized.</param>
    /// <returns>The camel case form of the word.</returns>
    public static string Camelize(this string lowercaseAndUnderscoredWord)
    {
        return Uncapitalize(Pascalize(lowercaseAndUnderscoredWord));
    }

    /// <summary>
    /// Converts a Pascal case word to an underscored format.
    /// </summary>
    /// <param name="pascalCasedWord">The Pascal case word to be underscored.</param>
    /// <returns>The underscored form of the word.</returns>
    public static string Underscore(this string pascalCasedWord)
    {
        var temp = UppercaseFollowedByLowercaseRegex().Replace(pascalCasedWord, "$1_$2");
        temp = LowercaseOrDigitToUppercaseRegex().Replace(temp, "$1_$2");
        temp = HyphenOrWhitespaceToUnderscoreRegex().Replace(temp, "_");

        return temp.ToLowerInvariant();
    }

    /// <summary>
    /// Capitalizes the first letter of a word.
    /// </summary>
    /// <param name="word">The word to be capitalized.</param>
    /// <returns>The word with its first letter capitalized.</returns>
    public static string Capitalize(this string word)
    {
        return word[..1].ToUpperInvariant() + word[1..].ToLowerInvariant();
    }

    /// <summary>
    /// Uppercases only the first letter of a string, preserving the rest as-is.
    /// Suitable for converting camelCase to PascalCase (e.g., "firstName" → "FirstName").
    /// </summary>
    /// <param name="word">The string to convert.</param>
    /// <returns>The string with its first letter uppercased.</returns>
    public static string UppercaseFirst(this string word)
    {
        if (string.IsNullOrEmpty(word))
        {
            return word;
        }

        return char.ToUpperInvariant(word[0]) + word[1..];
    }

    /// <summary>
    /// Converts the first letter of a word to lowercase.
    /// </summary>
    /// <param name="word">The word to be uncapitalized.</param>
    /// <returns>The word with its first letter in lowercase.</returns>
    public static string Uncapitalize(this string word)
    {
        return word[..1].ToLowerInvariant() + word[1..];
    }

    /// <summary>
    /// Converts an underscored word to a dashed (kebab case) format.
    /// </summary>
    /// <param name="underscoredWord">The underscored word to be dasherized.</param>
    /// <returns>The dashed form of the word.</returns>
    public static string Dasherize(this string underscoredWord)
    {
        return underscoredWord.Replace('_', '-');
    }

    private static void AddIrregular(string singular, string plural)
    {
        AddPlural($"({singular[0]}){singular[1..]}$", $"$1{plural[1..]}");
    }

    private static void AddUncountable(string word)
    {
        _uncountables.Add(word.ToLowerInvariant());
    }

    private static void AddPlural(string rule, string replacement)
    {
        _plurals.Add(new InflectorRule(rule, replacement));
    }

    private static string? ApplyRules(string word)
    {
        var result = word;

        if (_uncountables.Contains(word.ToLower(CultureInfo.InvariantCulture)))
        {
            return result;
        }

        for (var i = _plurals.Count - 1; i >= 0; i--)
        {
            if ((result = _plurals[i].Apply(word)) != null)
            {
                break;
            }
        }

        return result;
    }

    [GeneratedRegex("([A-Z]+)([A-Z][a-z])")]
    private static partial Regex UppercaseFollowedByLowercaseRegex();

    [GeneratedRegex(@"([a-z\d])([A-Z])")]
    private static partial Regex LowercaseOrDigitToUppercaseRegex();

    [GeneratedRegex(@"[-\s]")]
    private static partial Regex HyphenOrWhitespaceToUnderscoreRegex();
}
