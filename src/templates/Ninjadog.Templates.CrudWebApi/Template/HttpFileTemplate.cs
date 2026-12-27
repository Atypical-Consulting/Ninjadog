namespace Ninjadog.Templates.CrudWebAPI.Template;

/// <summary>
/// This template generates the .http file for testing API endpoints.
/// </summary>
public class HttpFileTemplate : NinjadogTemplate
{
    /// <inheritdoc />
    public override string Name => "HttpFile";

    /// <inheritdoc />
    public override NinjadogContentFile GenerateOne(NinjadogSettings ninjadogSettings)
    {
        var config = ninjadogSettings.Config;
        var fileName = $"{config.Name}.CrudWebAPI.http";

        var variables = config.Auth is null
            ? "@host = http://localhost:5084"
            : $"@host = http://localhost:5084\n# Paste the token that POST {EntityCode.GetUrl("/api/auth/login", config.Versioning)} returns\n@token = ";

        var sections = ninjadogSettings.Entities.FromKeys().Select(e => GenerateEntitySection(e, config));

        return CreateNinjadogContentFile(fileName, string.Join("\n\n", sections.Prepend(variables)), false);
    }

    private static string GenerateEntitySection(NinjadogEntityWithKey entity, NinjadogConfiguration config)
    {
        var st = entity.StringTokens;
        var key = entity.Properties.GetEntityKey();
        var url = $"{{{{host}}}}{EntityCode.GetUrl(st.ModelEndpoint, config.Versioning)}";
        var id = CSharp.TypeName(key.Type) == "Guid"
            ? Guid.Empty.ToString()
            : Uri.EscapeDataString(SampleValues.Get(key)?.Json.Trim('"') ?? "id");
        var authorization = config.Auth is null ? string.Empty : "\nAuthorization: Bearer {{token}}";

        return $$"""
                 # Get all {{st.ModelsHumanized}}
                 GET {{url}}
                 Accept: application/json{{authorization}}

                 ###

                 # Get {{st.ModelHumanized}} by id
                 GET {{url}}/{{id}}
                 Accept: application/json{{authorization}}

                 ###

                 # Create a new {{st.ModelHumanized}}
                 POST {{url}}
                 Content-Type: application/json{{authorization}}

                 {{GenerateJsonBody(entity, includeKey: entity.HasClientKey())}}

                 ###

                 # Update a {{st.ModelHumanized}}
                 PUT {{url}}/{{id}}
                 Content-Type: application/json{{authorization}}

                 {{GenerateJsonBody(entity, includeKey: false)}}

                 ###

                 # Delete a {{st.ModelHumanized}}
                 DELETE {{url}}/{{id}}{{authorization}}

                 ###
                 """;
    }

    private static string GenerateJsonBody(NinjadogEntityWithKey entity, bool includeKey)
    {
        var lines = entity.Properties.FromKeys()
            .Where(p => includeKey || !p.IsKey)
            .Select(p => $"  \"{char.ToLowerInvariant(p.PascalKey[0])}{p.PascalKey[1..]}\": {SampleValues.Get(p)?.Json ?? "null"}");

        return $"{{\n{string.Join(",\n", lines)}\n}}";
    }
}
