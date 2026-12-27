namespace Ninjadog.Templates.CrudWebAPI.Template;

/// <summary>
/// This template generates the AppJsonSerializerContext.cs file for Native AOT support.
/// It lists every type that the API reads or writes as JSON.
/// </summary>
public sealed class JsonSerializerContextTemplate : NinjadogTemplate
{
    /// <inheritdoc />
    public override string Name => "JsonSerializerContext";

    /// <inheritdoc />
    public override NinjadogContentFile GenerateOne(NinjadogSettings ninjadogSettings)
    {
        if (!ninjadogSettings.Config.Aot)
        {
            return NinjadogContentFile.Empty;
        }

        var rootNamespace = ninjadogSettings.Config.RootNamespace;
        const string fileName = "AppJsonSerializerContext.cs";

        var types = new List<string>
        {
            "FastEndpoints.ErrorResponse",
            "Microsoft.AspNetCore.Mvc.ProblemDetails",
            "Dictionary<string, string>",
            "Dictionary<string, string[]>"
        };

        foreach (var st in ninjadogSettings.Entities.FromKeys().Select(e => e.StringTokens))
        {
            types.AddRange(
            [
                st.ClassCreateModelRequest,
                st.ClassUpdateModelRequest,
                st.ClassGetModelRequest,
                st.ClassDeleteModelRequest,
                st.ClassModelResponse,
                st.ClassGetAllModelsResponse
            ]);
        }

        if (ninjadogSettings.Config.Auth is not null)
        {
            types.AddRange(["Auth.LoginRequest", "Auth.LoginResponse", "Auth.RegisterRequest", "Auth.RegisterResponse"]);
        }

        var content =
            $$"""

              using System.Text.Json;
              using System.Text.Json.Serialization;
              using {{rootNamespace}}.Contracts.Requests;
              using {{rootNamespace}}.Contracts.Responses;

              {{WriteFileScopedNamespace(rootNamespace)}}

              [JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
              {{string.Join("\n", types.Select(t => $"[JsonSerializable(typeof({t}))]"))}}
              public sealed partial class AppJsonSerializerContext : JsonSerializerContext;
              """;

        return CreateNinjadogContentFile(fileName, content);
    }
}
