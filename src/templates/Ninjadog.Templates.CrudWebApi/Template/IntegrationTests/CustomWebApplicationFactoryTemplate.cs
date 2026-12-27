using Ninjadog.Templates.CrudWebAPI.Template.Database;

namespace Ninjadog.Templates.CrudWebAPI.Template.IntegrationTests;

/// <summary>
/// This template generates the CustomWebApplicationFactory for integration testing
/// using WebApplicationFactory with a database of its own.
/// </summary>
public sealed class CustomWebApplicationFactoryTemplate : NinjadogTemplate
{
    /// <inheritdoc />
    public override string Name => "CustomWebApplicationFactory";

    /// <inheritdoc />
    public override NinjadogContentFile GenerateOne(NinjadogSettings ninjadogSettings)
    {
        var config = ninjadogSettings.Config;
        const string fileName = "CustomWebApplicationFactory.cs";

        var (usingDirective, _, connectionType) = DatabaseProviderHelper.GetConnectionFactoryDetails(config.DatabaseProvider);

        var (summary, fields, dispose) = config.DatabaseProvider == "sqlite"
            ? ("Runs the application on its own in-memory database.",
                """
                    private readonly SqliteConnection _connection;

                    public CustomWebApplicationFactory()
                    {
                        // The database exists as long as one connection stays open.
                        _connection = new SqliteConnection($"Data Source={Guid.NewGuid():N};Mode=Memory;Cache=Shared");
                        _connection.Open();
                    }

                    private string ConnectionString => _connection.ConnectionString;
                """,
                "_connection.Dispose();")
            : ("Runs the application on its own database, on the server of the TEST_DATABASE environment variable.",
                GenerateServerFields(config, connectionType),
                GenerateServerDispose(config.DatabaseProvider, connectionType));

        var jwt = config.Auth is null
            ? string.Empty
            : "\n        builder.UseSetting(\"Jwt:Secret\", \"integration-tests-only-secret-of-more-than-32-bytes\");";

        var rateLimit = config.RateLimit is null
            ? string.Empty
            : "\n        builder.ConfigureServices(s => s.Configure<RateLimiterOptions>(o => o.GlobalLimiter = null));";

        var content =
            $$"""

              using Microsoft.AspNetCore.Hosting;
              using Microsoft.AspNetCore.Mvc.Testing;
              {{(config.RateLimit is null ? string.Empty : "using Microsoft.AspNetCore.RateLimiting;\nusing Microsoft.Extensions.DependencyInjection;\n")}}{{usingDirective}}

              {{WriteFileScopedNamespace($"{config.RootNamespace}.IntegrationTests")}}

              /// <summary>
              /// {{summary}}
              /// </summary>
              public class CustomWebApplicationFactory : WebApplicationFactory<Program>
              {
              {{fields}}

                  protected override void ConfigureWebHost(IWebHostBuilder builder)
                  {
                      builder.UseEnvironment("Testing");
                      builder.UseSetting("Database:ConnectionString", ConnectionString);{{jwt}}{{rateLimit}}
                  }

                  protected override void Dispose(bool disposing)
                  {
                      base.Dispose(disposing);

                      if (disposing)
                      {
                          {{dispose}}
                      }
                  }
              }
              """;

        return CreateNinjadogContentFile(fileName, content);
    }

    private static string GenerateServerFields(NinjadogConfiguration config, string connectionType)
    {
        var server = DatabaseProviderHelper.GetConnectionString(config.Name, config.DatabaseProvider);

        return $$"""
                     private static readonly string ServerConnectionString =
                         Environment.GetEnvironmentVariable("TEST_DATABASE")
                         ?? {{CSharp.Literal(server)}};

                     private readonly string _database = $"test_{Guid.NewGuid():N}";

                     private string ConnectionString =>
                         new {{connectionType}}StringBuilder(ServerConnectionString) { ["Database"] = _database, Pooling = false }.ConnectionString;
                 """;
    }

    private static string GenerateServerDispose(string provider, string connectionType)
    {
        var (admin, sql) = provider == "sqlserver"
            ? ("master", "IF DB_ID('{_database}') IS NOT NULL BEGIN ALTER DATABASE {_database} SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE {_database}; END")
            : ("postgres", "DROP DATABASE IF EXISTS {_database} WITH (FORCE)");

        return $$"""
                 var admin = new {{connectionType}}StringBuilder(ServerConnectionString) { ["Database"] = "{{admin}}" };
                             using var connection = new {{connectionType}}(admin.ConnectionString);
                             connection.Open();
                             using var command = connection.CreateCommand();
                             command.CommandText = $"{{sql}}";
                             command.ExecuteNonQuery();
                 """;
    }
}
