using Ninjadog.Templates.CrudWebAPI.Template.Database;

namespace Ninjadog.Templates.CrudWebAPI.Template.Docker;

/// <summary>
/// This template generates a docker-compose.yml file for the Web API project.
/// </summary>
public class DockerComposeTemplate : NinjadogTemplate
{
    private const string DependsOnDatabase = "\n    depends_on:\n      db:\n        condition: service_healthy";

    private const string SqlServer =
        """

          db:
            image: mcr.microsoft.com/mssql/server:2022-latest
            ports:
              - "1433:1433"
            volumes:
              - db-data:/var/opt/mssql/data
            environment:
              ACCEPT_EULA: "Y"
              MSSQL_SA_PASSWORD: Your_Strong_Password123
            healthcheck:
              test: /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "Your_Strong_Password123" -C -Q "SELECT 1" -b
              interval: 10s
              timeout: 5s
              retries: 5

        """;

    /// <inheritdoc />
    public override string Name => "DockerCompose";

    /// <inheritdoc />
    public override NinjadogContentFile GenerateOne(NinjadogSettings ninjadogSettings)
    {
        var config = ninjadogSettings.Config;
        var service = CSharp.Slug(config.Name);
        var connectionString = DatabaseProviderHelper.GetConnectionString(config.Name, config.DatabaseProvider, host: "db");

        // Compose refuses to start without the secret, and never sees a default one.
        var secret = config.Auth is null
            ? string.Empty
            : "\n      Jwt__Secret: ${JWT_SECRET:?Set JWT_SECRET to a random value of at least 32 bytes}"
                + "\n      Admin__Email: ${ADMIN_EMAIL:-}\n      Admin__Password: ${ADMIN_PASSWORD:-}";

        var (dependency, database, volume) = config.DatabaseProvider switch
        {
            "postgresql" => (DependsOnDatabase, GeneratePostgres(service), "db-data"),
            "sqlserver" => (DependsOnDatabase, SqlServer, "db-data"),
            _ => ("\n    volumes:\n      - app-data:/app/data", string.Empty, "app-data")
        };

        var content =
            $$"""
              services:
                {{service}}:
                  build:
                    context: .
                    dockerfile: Dockerfile
                  ports:
                    - "8080:8080"{{dependency}}
                  environment:
                    ASPNETCORE_ENVIRONMENT: Production
                    Database__ConnectionString: {{CSharp.Json(connectionString.Replace("$", "$$", StringComparison.Ordinal))}}{{secret}}
              {{database}}
              volumes:
                {{volume}}:
              """;

        return CreateNinjadogContentFile("docker-compose.yml", content, false);
    }

    private static string GeneratePostgres(string database)
    {
        return $$"""

                   db:
                     image: postgres:17
                     ports:
                       - "5432:5432"
                     volumes:
                       - db-data:/var/lib/postgresql/data
                     environment:
                       POSTGRES_DB: {{database}}
                       POSTGRES_USER: postgres
                       POSTGRES_PASSWORD: postgres
                     healthcheck:
                       test: ["CMD-SHELL", "pg_isready -U postgres"]
                       interval: 5s
                       timeout: 5s
                       retries: 5

                 """;
    }
}
