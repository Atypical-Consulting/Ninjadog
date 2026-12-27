using System.Text.Json;
using Json.Schema;
using Ninjadog.Settings.Schema;

namespace Ninjadog.Settings.Validation;

/// <summary>
/// Validates raw JSON strings against the Ninjadog JSON Schema.
/// </summary>
public static class SchemaValidator
{
    private static readonly Lazy<JsonElement> _schema = new(() => JsonElement.Parse(SchemaProvider.GetSchemaText()));

    /// <summary>
    /// Validates a JSON string against the Ninjadog schema.
    /// </summary>
    /// <param name="json">The raw JSON string to validate.</param>
    /// <returns>A <see cref="SchemaValidationResult"/> containing any schema violations.</returns>
    public static SchemaValidationResult Validate(string json)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json, new JsonDocumentOptions { AllowDuplicateProperties = false });
        }
        catch (JsonException ex)
        {
            return new SchemaValidationResult(
                false,
                [
                    new ValidationDiagnostic(
                        "SCHEMA",
                        $"Invalid JSON: {ex.Message}",
                        ValidationSeverity.Error,
                        "$")
                ]);
        }

        var evaluationOptions = new EvaluationOptions
        {
            OutputFormat = OutputFormat.List
        };

        var result = SchemaProvider.Schema.Evaluate(document.RootElement, evaluationOptions);

        if (result.IsValid)
        {
            return SchemaValidationResult.Success();
        }

        var diagnostics = new List<ValidationDiagnostic>();

        foreach (var detail in (result.Details ?? []).Where(d => !d.IsValid && d.Errors is not null))
        {
            var path = detail.InstanceLocation.ToString() is { Length: > 0 } location ? location : "$";

            // The containers of an invalid value only say that something inside them is invalid.
            foreach (var (keyword, error) in detail.Errors!.Where(e => e.Key is not ("properties" or "propertyNames" or "additionalProperties" or "items")))
            {
                diagnostics.Add(new ValidationDiagnostic(
                    "SCHEMA",
                    Describe(keyword, error, detail),
                    ValidationSeverity.Error,
                    path));
            }
        }

        // If we got no specific diagnostics but validation failed, add a generic one
        if (diagnostics.Count == 0)
        {
            diagnostics.Add(new ValidationDiagnostic(
                "SCHEMA",
                "JSON does not conform to the Ninjadog schema.",
                ValidationSeverity.Error,
                "$"));
        }

        return new SchemaValidationResult(false, diagnostics);
    }

    private static string Describe(string keyword, string error, EvaluationResults detail)
    {
        switch (keyword)
        {
            // The only schema that rejects every value is "additionalProperties": false.
            case "":
                var parentPath = detail.EvaluationPath.ToString()[..^"/additionalProperties".Length];
                var parent = GetSchema(parentPath);
                var allowed = parent.GetProperty("properties").EnumerateObject().Select(p => p.Name).Where(name => name != "$schema");
                return $"Unknown property '{detail.InstanceLocation.ToString().Split('/')[^1]}'. Allowed here: {string.Join(", ", allowed)}.";
            case "enum":
                return $"Expected one of: {string.Join(", ", GetSchema(detail.EvaluationPath.ToString()).GetProperty("enum").EnumerateArray())}.";
            case "pattern":
                var schema = GetSchema(detail.EvaluationPath.ToString());
                return $"Expected a value that matches {schema.GetProperty("pattern")}. {schema.GetProperty("description")}";
            default:
                return error;
        }
    }

    /// <summary>
    /// Follows the evaluation path through the schema and its references.
    /// </summary>
    private static JsonElement GetSchema(string evaluationPath)
    {
        return Follow(_schema.Value, evaluationPath);

        static JsonElement Follow(JsonElement start, string path)
        {
            var element = start;
            foreach (var segment in path.Split('/', StringSplitOptions.RemoveEmptyEntries))
            {
                // The library repeats some keywords, such as items/items.
                if (element.TryGetProperty(segment, out var child))
                {
                    element = segment == "$ref" ? Follow(_schema.Value, child.GetString()!.TrimStart('#')) : child;
                }
            }

            return element;
        }
    }
}
