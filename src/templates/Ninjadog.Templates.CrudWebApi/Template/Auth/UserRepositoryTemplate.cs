using Ninjadog.Templates.CrudWebAPI.Template.Database;

namespace Ninjadog.Templates.CrudWebAPI.Template.Auth;

/// <summary>
/// Generates the UserRepository class with Dapper implementation.
/// </summary>
public class UserRepositoryTemplate : AuthTemplateBase
{
    /// <inheritdoc />
    public override string Name => "UserRepository";

    /// <inheritdoc />
    protected override NinjadogContentFile GenerateAuthContent(
        NinjadogSettings settings, NinjadogAuthConfiguration auth)
    {
        var rootNamespace = settings.Config.RootNamespace;
        var provider = settings.Config.DatabaseProvider;
        var table = DatabaseProviderHelper.Quote(GetTableName(settings), provider);
        string[] names = ["Id", "Email", "PasswordHash", "Roles", "CreatedAt"];
        var columns = string.Join(", ", names.Select(n => DatabaseProviderHelper.Quote(n, provider)));
        var values = string.Join(", ", names.Select(n => $"@{n}"));
        var byEmail = $"FROM {table} WHERE {DatabaseProviderHelper.Quote("Email", provider)} = @Email";
        const string fileName = "UserRepository.cs";

        var content =
            $$"""

              using Dapper;
              using {{rootNamespace}}.Database;

              {{WriteFileScopedNamespace($"{rootNamespace}.Auth")}}
              {{(settings.Config.Aot ? "\n[DapperAot]" : string.Empty)}}
              public class UserRepository(IDbConnectionFactory connectionFactory) : IUserRepository
              {
                  public async Task<User?> GetByEmailAsync(string email)
                  {
                      using var connection = await connectionFactory.CreateConnectionAsync();
                      return await connection.QuerySingleOrDefaultAsync<User>(
                          {{CSharp.Literal($"SELECT {columns} {byEmail}")}},
                          new { Email = User.NormalizeEmail(email) });
                  }

                  public async Task<bool> ExistsAsync(string email)
                  {
                      using var connection = await connectionFactory.CreateConnectionAsync();
                      return await connection.ExecuteScalarAsync<bool>(
                          {{CSharp.Literal($"SELECT COUNT(*) {byEmail}")}},
                          new { Email = User.NormalizeEmail(email) });
                  }

                  public async Task CreateAsync(User user)
                  {
                      using var connection = await connectionFactory.CreateConnectionAsync();
                      await connection.ExecuteAsync(
                          {{CSharp.Literal($"INSERT INTO {table} ({columns}) VALUES ({values})")}},
                          user);
                  }
              }
              """;

        return CreateNinjadogContentFile(fileName, content);
    }
}
