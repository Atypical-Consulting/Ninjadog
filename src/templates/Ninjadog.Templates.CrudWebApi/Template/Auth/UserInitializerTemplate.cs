using Ninjadog.Templates.CrudWebAPI.Template.Database;

namespace Ninjadog.Templates.CrudWebAPI.Template.Auth;

/// <summary>
/// Generates the UserInitializer class that creates the Users table.
/// </summary>
public class UserInitializerTemplate : AuthTemplateBase
{
    /// <inheritdoc />
    public override string Name => "UserInitializer";

    /// <inheritdoc />
    protected override NinjadogContentFile GenerateAuthContent(
        NinjadogSettings settings, NinjadogAuthConfiguration auth)
    {
        var rootNamespace = settings.Config.RootNamespace;
        var provider = settings.Config.DatabaseProvider;
        const string fileName = "UserInitializer.cs";

        var createTable = DatabaseProviderHelper.GetCreateTable(GetTableName(settings), provider);
        var textType = DatabaseProviderHelper.MapToDbType("string", provider);
        var indexedTextType = DatabaseProviderHelper.MapToDbType("string", provider, indexed: true);
        var dateTimeType = DatabaseProviderHelper.MapToDbType("DateTime", provider);

        var content =
            $$""""

              using Dapper;
              using {{rootNamespace}}.Database;

              {{WriteFileScopedNamespace($"{rootNamespace}.Auth")}}
              {{(settings.Config.Aot ? "\n[DapperAot]" : string.Empty)}}
              public class UserInitializer(IDbConnectionFactory connectionFactory, IConfiguration config)
              {
                  public async Task InitializeAsync()
                  {
                      using var connection = await connectionFactory.CreateConnectionAsync();
                      await connection.ExecuteAsync(
                          """
                          {{createTable}} (
                              {{Quote("Id")}} {{indexedTextType}} PRIMARY KEY NOT NULL,
                              {{Quote("Email")}} {{indexedTextType}} NOT NULL UNIQUE,
                              {{Quote("PasswordHash")}} {{textType}} NOT NULL,
                              {{Quote("Roles")}} {{textType}} NOT NULL,
                              {{Quote("CreatedAt")}} {{dateTimeType}} NOT NULL
                          )
                          """);

                      // The first admin: nobody can register as one. The other roles are in the Roles column, comma separated.
                      if (config["Admin:Email"] is not { Length: > 0 } email || config["Admin:Password"] is not { Length: > 0 } password)
                      {
                          return;
                      }

                      var users = new UserRepository(connectionFactory);
                      if (!await users.ExistsAsync(email))
                      {
                          await users.CreateAsync(new User
                          {
                              Email = email,
                              PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
                              Roles = "Admin"
                          });
                      }
                  }
              }
              """";

        return CreateNinjadogContentFile(fileName, content);

        string Quote(string name) => DatabaseProviderHelper.Quote(name, provider);
    }
}
