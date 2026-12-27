namespace Ninjadog.Templates.CrudWebAPI.Setup;

/// <summary>
/// The template set that generates a CRUD Web API. Every package version of the generated projects is pinned here.
/// </summary>
public sealed class CrudTemplateManifest : NinjadogTemplateManifest
{
    /// <summary>
    /// Gets the packages referenced by the generated integration test project, as "Id:Version".
    /// </summary>
    public static IReadOnlyList<string> TestNuGetPackages { get; } =
    [
        "Microsoft.AspNetCore.Mvc.Testing:10.0.5",
        "Microsoft.NET.Test.Sdk:17.14.1",
        "xunit:2.9.3",
        "xunit.runner.visualstudio:3.1.1",
        "FluentAssertions:8.3.0",
    ];

    /// <inheritdoc />
    public override string Name => "CrudWebAPI";

    /// <inheritdoc />
    public override IReadOnlyList<string> NuGetPackages { get; } =
    [
        "Dapper:2.1.72",
        "Dapper.AOT:1.0.48",
        "FastEndpoints:8.0.1",
        "FastEndpoints.ClientGen:8.0.1",
        "FastEndpoints.Swagger:8.0.1",
        "FluentValidation:12.1.1",
        "ValueOf:2.0.31",
        "Microsoft.Data.Sqlite:10.0.5",
        "Npgsql:10.0.2",
        "Microsoft.Data.SqlClient:6.1.4",
        "Microsoft.AspNetCore.Authentication.JwtBearer:10.0.5",
        "BCrypt.Net-Next:4.1.0",
        "Serilog.AspNetCore:9.0.0",
        "Serilog.Sinks.File:6.0.0",
    ];

    /// <inheritdoc />
    public override NinjadogTemplates Templates { get; } = new CrudTemplates();
}
