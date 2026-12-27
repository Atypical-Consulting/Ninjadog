namespace Ninjadog.Templates.CrudWebAPI.Template.Repositories;

/// <summary>
/// This template generates the repository for a given entity.
/// </summary>
public sealed class RepositoryTemplate
    : NinjadogTemplate
{
    private SqlGenerationContext _sql;
    private bool _aot;

    /// <inheritdoc />
    public override string Name => "Repository";

    /// <inheritdoc />
    public override IEnumerable<NinjadogContentFile> GenerateMany(NinjadogSettings ninjadogSettings)
    {
        _sql = new SqlGenerationContext(
            ninjadogSettings.Config.SoftDelete,
            ninjadogSettings.Config.Auditing,
            ninjadogSettings.Config.DatabaseProvider,
            ninjadogSettings.Config.Auth is not null);
        _aot = ninjadogSettings.Config.Aot;
        return base.GenerateMany(ninjadogSettings);
    }

    /// <inheritdoc />
    public override NinjadogContentFile GenerateOneByEntity(
        NinjadogEntityWithKey entity, string rootNamespace)
    {
        var st = entity.StringTokens;
        var ns = $"{rootNamespace}.Repositories";
        var fileName = $"{st.ClassModelRepository}.cs";
        var entityKey = entity.Properties.GetEntityKey();

        var keyType = CSharp.TypeName(entityKey.Type);

        var access = entity.GetAccess(_sql.HasAuth);
        var readsOwn = access.Read == NinjadogEntityAccess.Owner;
        var writesOwn = access.Write == NinjadogEntityAccess.Owner;
        const string owner = "CreatedBy = currentUser.Id, IsAdmin = currentUser.IsAdmin ? 1 : 0";
        var setOwner = access.HasOwner ? $"{st.VarModelDto}.CreatedBy = currentUser.Id;\n        " : string.Empty;

        var dapperAotAttribute = _aot ? "\n[DapperAot]" : string.Empty;

        var insert = CSharp.Literal(SqlQueryBuilder.GenerateInsertQuery(entity, _sql));
        var createBody = entity.HasDatabaseKey()
            ? $"""
               {st.VarModelDto}.{entityKey.PascalKey} = await connection.ExecuteScalarAsync<{keyType}>(
                           {insert},
                           {st.VarModelDto});

                       return true;
               """
            : $"""
               var result = await connection.ExecuteAsync(
                           {insert},
                           {st.VarModelDto});

                       return result > 0;
               """;

        var updateBody = SqlQueryBuilder.GenerateUpdateQuery(entity, _sql) is { } update
            ? $"""
               using var connection = await connectionFactory.CreateConnectionAsync();

                       var result = await connection.ExecuteAsync(
                           {CSharp.Literal(update)},
                           {st.VarModelDto});

                       return result > 0;
               """
            : $"return await GetAsync({st.VarModelDto}.{entityKey.PascalKey}) is not null;";

        // DynamicParameters does not use the type handlers of Dapper.AOT, and SQLite stores a Guid as text.
        var filterValue = _aot && _sql.Provider is not ("postgresql" or "sqlserver")
            ? "value is Guid ? value.ToString() : value"
            : "value";

        // The key comes last in every order, so that pages never overlap.
        var keyColumn = _sql.Quote(entityKey.PascalKey);
        var sortableColumns = string.Join(
            ",\n",
            entity.Properties.FromKeys().Select(p =>
                $"        [\"{p.PascalKey}\"] = {CSharp.Literal(_sql.Quote(p.PascalKey))}"));

        var canWrite = writesOwn
            ? $$"""
                  private async Task<bool> CanWriteAsync({{keyType}} id)
                  {
                      using var connection = await connectionFactory.CreateConnectionAsync();

                      return await connection.ExecuteScalarAsync<int>(
                          {{CSharp.Literal(SqlQueryBuilder.GenerateCanWriteQuery(entity, _sql))}},
                          new { {{entityKey.PascalKey}} = id, {{owner}} }) > 0;
                  }


              """
            : string.Empty;

        var addOwner = readsOwn
            ? "\n        parameters.Add(\"CreatedBy\", currentUser.Id);\n        parameters.Add(\"IsAdmin\", currentUser.IsAdmin ? 1 : 0);"
            : string.Empty;

        var content =
            $$"""

              using {{rootNamespace}}.Contracts.Data;
              using {{rootNamespace}}.Database;
              using Dapper;

              {{WriteFileScopedNamespace(ns)}}
              {{dapperAotAttribute}}
              public partial class {{st.ClassModelRepository}}(IDbConnectionFactory connectionFactory{{(access.HasOwner ? ", Auth.CurrentUser currentUser" : string.Empty)}})
                  : {{st.InterfaceModelRepository}}
              {
                  // Only these names reach the SQL text; every value is a parameter.
                  private static readonly Dictionary<string, string> Columns = new(StringComparer.OrdinalIgnoreCase)
                  {
              {{sortableColumns}}
                  };

                  public async Task<bool> CreateAsync({{st.ClassModelDto}} {{st.VarModelDto}})
                  {
                      using var connection = await connectionFactory.CreateConnectionAsync();

                      {{setOwner}}{{createBody}}
                  }

                  public async Task<{{st.ClassModelDto}}?> GetAsync({{keyType}} id)
                  {
                      using var connection = await connectionFactory.CreateConnectionAsync();

                      return await connection.QuerySingleOrDefaultAsync<{{st.ClassModelDto}}>(
                          {{CSharp.Literal(SqlQueryBuilder.GenerateSelectOneQuery(entity, _sql))}},
                          new { {{entityKey.PascalKey}} = id{{(readsOwn ? $", {owner}" : string.Empty)}} });
                  }

                  public async Task<IEnumerable<{{st.ClassModelDto}}>> GetAllAsync(
                      int page, int pageSize,
                      Dictionary<string, object>? filters = null,
                      string? sortBy = null,
                      bool sortDescending = false)
                  {
                      using var connection = await connectionFactory.CreateConnectionAsync();

                      var (where, parameters) = BuildFilters(filters);
                      parameters.Add("PageSize", pageSize);
                      parameters.Add("Offset", (page - 1L) * pageSize);

                      var sql = {{CSharp.Literal(SqlQueryBuilder.GenerateSelectAllQuery(entity, _sql, "*"))}}
                          + $"{where} ORDER BY {BuildOrderBy(sortBy, sortDescending)} {{SqlQueryBuilder.GeneratePaging(_sql)}}";

                      return await connection.QueryAsync<{{st.ClassModelDto}}>(sql, parameters);
                  }

                  public async Task<int> CountAsync(Dictionary<string, object>? filters = null)
                  {
                      using var connection = await connectionFactory.CreateConnectionAsync();

                      var (where, parameters) = BuildFilters(filters);
                      var sql = {{CSharp.Literal(SqlQueryBuilder.GenerateSelectAllQuery(entity, _sql, "COUNT(*)"))}} + where;

                      return await connection.ExecuteScalarAsync<int>(sql, parameters);
                  }

                  public async Task<bool> UpdateAsync({{st.ClassModelDto}} {{st.VarModelDto}})
                  {
                      {{(writesOwn ? GenerateGuard($"{st.VarModelDto}.{entityKey.PascalKey}") : string.Empty)}}{{updateBody}}
                  }

                  public async Task<bool> DeleteAsync({{keyType}} id)
                  {
                      {{(writesOwn ? GenerateGuard("id") : string.Empty)}}using var connection = await connectionFactory.CreateConnectionAsync();

                      var result = await connection.ExecuteAsync(
                          {{CSharp.Literal(SqlQueryBuilder.GenerateDeleteQuery(entity, _sql))}},
                          new { {{entityKey.PascalKey}} = id });

                      return result > 0;
                  }

              {{canWrite}}    private {{(readsOwn ? string.Empty : "static ")}}(string Where, DynamicParameters Parameters) BuildFilters(Dictionary<string, object>? filters)
                  {
                      var where = string.Empty;
                      var parameters = new DynamicParameters();{{addOwner}}

                      foreach (var (name, value) in filters ?? [])
                      {
                          if (Columns.TryGetValue(name, out var column))
                          {
                              where += $" AND {column} = @Filter_{name}";
                              parameters.Add($"Filter_{name}", {{filterValue}});
                          }
                      }

                      return (where, parameters);
                  }

                  private static string BuildOrderBy(string? sortBy, bool sortDescending)
                  {
                      const string key = {{CSharp.Literal(keyColumn)}};
                      var direction = sortDescending ? "DESC" : "ASC";

                      return Columns.TryGetValue(sortBy ?? string.Empty, out var column) && column != key
                          ? $"{column} {direction}, {key}"
                          : $"{key} {direction}";
                  }
              }
              """;

        return CreateNinjadogContentFile(fileName, content);
    }

    private static string GenerateGuard(string key)
    {
        return $$"""
                 if (!await CanWriteAsync({{key}}))
                         {
                             return false;
                         }


                 """ + "        ";
    }
}
