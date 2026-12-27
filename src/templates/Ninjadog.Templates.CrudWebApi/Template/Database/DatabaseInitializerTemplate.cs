namespace Ninjadog.Templates.CrudWebAPI.Template.Database;

/// <summary>
/// This template generates the database initializer for the entities.
/// </summary>
public sealed class DatabaseInitializerTemplate
    : NinjadogTemplate
{
    /// <inheritdoc />
    public override string Name => "DatabaseInitializer";

    /// <inheritdoc />
    public override NinjadogContentFile GenerateOne(NinjadogSettings ninjadogSettings)
    {
        var config = ninjadogSettings.Config;
        var entities = ninjadogSettings.Entities.FromKeys().ParentsFirst();
        var ns = $"{config.RootNamespace}.Database";
        const string fileName = "DatabaseInitializer.cs";

        var ensureDatabase = config.DatabaseProvider == "sqlite"
            ? string.Empty
            : "await connectionFactory.EnsureDatabaseAsync();\n        ";

        var statements = string.Join("\n\n", entities.Select(e =>
            $""""
                    await connection.ExecuteAsync(
                        """
                        {TableSql.CreateTable(e, entities, config).Replace("\n", "\n            ", StringComparison.Ordinal)}
                        """);
            """"));

        var content =
            $$"""

              using Dapper;

              {{WriteFileScopedNamespace(ns)}}
              {{(config.Aot ? "\n[DapperAot]" : string.Empty)}}
              public partial class DatabaseInitializer(IDbConnectionFactory connectionFactory)
              {
                  public async Task InitializeAsync()
                  {
                      {{ensureDatabase}}using var connection = await connectionFactory.CreateConnectionAsync();

              {{statements}}
                  }
              }
              """;

        return CreateNinjadogContentFile(fileName, content);
    }
}
