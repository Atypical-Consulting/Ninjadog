using System.Globalization;

namespace Ninjadog.Templates.CrudWebAPI.Template.Validation;

/// <summary>
/// Shared utility for generating FluentValidation rules from entity properties.
/// Used by both CreateRequestValidatorTemplate and UpdateRequestValidatorTemplate.
/// </summary>
internal static class ValidationRuleGenerator
{
    internal static string GenerateValidationRules(NinjadogEntityWithKey entity, string provider)
    {
        var rules = entity.Properties.FromKeys()
            .Where(p => !p.IsKey || entity.HasClientKey())
            .Select(p => (p.PascalKey, Rules: GetRules(p, provider)))
            .Where(x => x.Rules.Count > 0)
            .Select(x => $"        RuleFor(x => x.{x.PascalKey})\n            {string.Join("\n            ", x.Rules)};");

        return string.Join("\n\n", rules);
    }

    private static List<string> GetRules(NinjadogEntityPropertyWithKey p, string provider)
    {
        var rules = new List<string>();
        var type = CSharp.TypeName(p.Type);

        // 0 and false are values: a required number or boolean is checked when the JSON is read.
        if ((p.Required || p.IsKey) && type is "string" or "byte[]" or "Guid")
        {
            rules.Add($".NotEmpty().WithMessage(\"{p.PascalKey} is required!\")");
        }

        if (type == "string")
        {
            if (p.MaxLength is { } maxLength)
            {
                rules.Add($".MaximumLength({maxLength})");
            }

            if (p.MinLength is { } minLength)
            {
                rules.Add($".MinimumLength({minLength})");
            }

            if (p.Pattern is not null)
            {
                rules.Add($".Matches({CSharp.Literal(p.Pattern)})");
            }

            if (p.IsKey)
            {
                // No URL can carry such a key, so the record could never be read, updated or deleted.
                rules.Add($".Matches({CSharp.Literal(@"^(?!\.{1,2}\z)[^/\0]*\z")}).WithMessage(\"{p.PascalKey} must not contain '/' and must not be '.' or '..'.\")");
            }
        }

        if (CSharp.IsNumeric(p.Type))
        {
            var (lowest, highest) = GetLimits(type, provider);
            var min = p.Min is { } minValue ? Number(minValue, type) : lowest;
            var max = p.Max is { } maxValue ? Number(maxValue, type) : highest;

            if (min is not null)
            {
                rules.Add($".GreaterThanOrEqualTo({min})");
            }

            if (max is not null)
            {
                rules.Add($".LessThanOrEqualTo({max})");
            }
        }

        if (CSharp.IsEnum(p.Type))
        {
            rules.Add(".IsInEnum()");
        }

        return rules;
    }

    /// <summary>
    /// Gets the limits of what can be read back. JSON reads 1e999 as infinity, which cannot be written to a response,
    /// and SQLite rounds a large decimal to a number that is larger than the largest decimal.
    /// </summary>
    private static (string? Lowest, string? Highest) GetLimits(string type, string provider)
    {
        return type switch
        {
            "float" or "double" => ($"{type}.MinValue", $"{type}.MaxValue"),
            "decimal" when provider == "sqlite" => ("-7.9e28m", "7.9e28m"),
            _ => (null, null)
        };
    }

    private static string Number(decimal value, string type)
    {
        var suffix = type switch
        {
            "decimal" => "m",
            "float" => "f",
            "double" => "d",
            _ => string.Empty
        };

        return value.ToString(CultureInfo.InvariantCulture) + suffix;
    }
}
