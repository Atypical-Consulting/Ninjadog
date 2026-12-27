using System.Globalization;

namespace Ninjadog.Templates.CrudWebAPI.Template.Validation;

/// <summary>
/// Shared utility for generating FluentValidation rules from entity properties.
/// Used by both CreateRequestValidatorTemplate and UpdateRequestValidatorTemplate.
/// </summary>
internal static class ValidationRuleGenerator
{
    internal static string GenerateValidationRules(NinjadogEntityWithKey entity)
    {
        var rules = entity.Properties.FromKeys()
            .Where(p => !p.IsKey || entity.HasClientKey())
            .Select(p => (p.PascalKey, Rules: GetRules(p)))
            .Where(x => x.Rules.Count > 0)
            .Select(x => $"        RuleFor(x => x.{x.PascalKey})\n            {string.Join("\n            ", x.Rules)};");

        return string.Join("\n\n", rules);
    }

    private static List<string> GetRules(NinjadogEntityPropertyWithKey p)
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
        }

        if (CSharp.IsNumeric(p.Type))
        {
            if (p.Min is { } min)
            {
                rules.Add($".GreaterThanOrEqualTo({Number(min, type)})");
            }

            if (p.Max is { } max)
            {
                rules.Add($".LessThanOrEqualTo({Number(max, type)})");
            }
        }

        if (CSharp.IsEnum(p.Type))
        {
            rules.Add(".IsInEnum()");
        }

        return rules;
    }

    private static string Number(decimal value, string type)
    {
        var suffix = type switch
        {
            "decimal" => "m",
            "float" => "f",
            _ => string.Empty
        };

        return value.ToString(CultureInfo.InvariantCulture) + suffix;
    }
}
