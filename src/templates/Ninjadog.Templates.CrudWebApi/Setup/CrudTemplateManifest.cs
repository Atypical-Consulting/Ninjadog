namespace Ninjadog.Templates.CrudWebAPI.Setup;

/// <summary>
/// The template set that generates a CRUD Web API. Every package version of the generated projects is pinned here.
/// </summary>
public sealed class CrudTemplateManifest : NinjadogTemplateManifest
{
    // Referenced for its version only: another package brings an older one with a known vulnerability.
    private const string PatchedCryptography = "Microsoft.Bcl.Cryptography:10.0.16";

    /// <summary>
    /// Gets the packages referenced by the generated integration test project, as "Id:Version".
    /// </summary>
    public static IReadOnlyList<string> TestPackages { get; } =
    [
        "Microsoft.AspNetCore.Mvc.Testing:10.0.16",
        "Microsoft.NET.Test.Sdk:18.0.1",
        "xunit:2.9.3",
        "xunit.runner.visualstudio:3.1.5",
    ];

    /// <inheritdoc />
    public override string Name => "CrudWebAPI";

    /// <inheritdoc />
    public override NinjadogTemplates Templates { get; } = new CrudTemplates();

    /// <inheritdoc />
    public override IReadOnlyList<string> GetPackages(NinjadogConfiguration config)
    {
        ArgumentNullException.ThrowIfNull(config);

        string[] database = config.DatabaseProvider switch
        {
            "postgresql" => ["Npgsql:10.0.4"],
            "sqlserver" => ["Microsoft.Data.SqlClient:7.1.2", PatchedCryptography],
            _ => ["Microsoft.Data.Sqlite:10.0.16"],
        };

        // Swagger and the generated clients rely on reflection, which Native AOT does not have.
        // YamlDotNet is, like the cryptography package, referenced for its version only.
        string[] publishing = config.Aot
            ? ["Dapper.AOT:1.1.0", "FastEndpoints.Generator:8.3.0"]
            : ["FastEndpoints.ClientGen:8.3.0", "FastEndpoints.Swagger:8.3.0", "YamlDotNet:18.1.2"];

        string[] auth = config.Auth is null
            ? []
            : ["BCrypt.Net-Next:4.2.1", "Microsoft.AspNetCore.Authentication.JwtBearer:10.0.16", PatchedCryptography];

        string[] always = ["Dapper:2.1.100", "FastEndpoints:8.3.0", "Serilog.AspNetCore:10.0.0"];

        return [.. always.Concat(database).Concat(publishing).Concat(auth).Distinct().Order(StringComparer.Ordinal)];
    }
}
