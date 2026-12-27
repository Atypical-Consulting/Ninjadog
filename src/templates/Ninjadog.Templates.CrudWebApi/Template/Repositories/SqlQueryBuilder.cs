using Ninjadog.Templates.CrudWebAPI.Template.Database;

namespace Ninjadog.Templates.CrudWebAPI.Template.Repositories;

/// <summary>
/// Centralizes SQL query generation for repository templates.
/// Handles provider-specific SQL, soft delete, and auditing concerns.
/// </summary>
internal static class SqlQueryBuilder
{
    /// <summary>
    /// Generates an INSERT statement. It returns the key when the database assigns it.
    /// </summary>
    internal static string GenerateInsertQuery(NinjadogEntityWithKey entity, SqlGenerationContext sql)
    {
        var key = sql.Quote(entity.Properties.GetEntityKey().PascalKey);
        var properties = entity.Properties.FromKeys().Where(p => !p.IsKey || !entity.HasDatabaseKey()).ToList();
        var columns = properties.ConvertAll(p => sql.Quote(p.PascalKey));
        var values = properties.ConvertAll(p => $"@{p.PascalKey}");

        if (sql.Auditing)
        {
            var now = DatabaseProviderHelper.GetNowFunction(sql.Provider);
            columns.AddRange([sql.Quote("CreatedAt"), sql.Quote("UpdatedAt")]);
            values.AddRange([now, now]);
        }

        var columnList = columns.Count == 0 ? string.Empty : $" ({string.Join(", ", columns)})";
        var valueList = columns.Count == 0 ? "DEFAULT VALUES" : $"VALUES ({string.Join(", ", values)})";
        var insert = $"INSERT INTO {sql.Quote(entity.StringTokens.Models)}{columnList}";

        return (entity.HasDatabaseKey(), sql.Provider) switch
        {
            (true, "sqlserver") => $"{insert} OUTPUT INSERTED.{key} {valueList}",
            (true, _) => $"{insert} {valueList} RETURNING {key}",
            _ => $"{insert} {valueList}"
        };
    }

    /// <summary>
    /// Generates the SELECT statement for a single row.
    /// </summary>
    internal static string GenerateSelectOneQuery(NinjadogEntityWithKey entity, SqlGenerationContext sql)
    {
        return $"SELECT * FROM {sql.Quote(entity.StringTokens.Models)}{GenerateKeyFilter(entity, sql)}";
    }

    /// <summary>
    /// Generates the SELECT statement for a list, without filters, order and paging.
    /// </summary>
    internal static string GenerateSelectAllQuery(NinjadogEntityWithKey entity, SqlGenerationContext sql, string columns)
    {
        // Every filter starts with AND.
        var filter = sql.SoftDelete ? $"{sql.Quote("IsDeleted")} = 0" : "1 = 1";
        return $"SELECT {columns} FROM {sql.Quote(entity.StringTokens.Models)} WHERE {filter}";
    }

    /// <summary>
    /// Generates the paging clause.
    /// </summary>
    internal static string GeneratePaging(SqlGenerationContext sql)
    {
        return sql.Provider == "sqlserver"
            ? "OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY"
            : "LIMIT @PageSize OFFSET @Offset";
    }

    /// <summary>
    /// Generates an UPDATE statement, or null when the entity has nothing but a key.
    /// </summary>
    internal static string? GenerateUpdateQuery(NinjadogEntityWithKey entity, SqlGenerationContext sql)
    {
        var assignments = entity.Properties.FromKeys()
            .Where(p => !p.IsKey)
            .Select(p => $"{sql.Quote(p.PascalKey)} = @{p.PascalKey}")
            .ToList();

        if (sql.Auditing)
        {
            assignments.Add($"{sql.Quote("UpdatedAt")} = {DatabaseProviderHelper.GetNowFunction(sql.Provider)}");
        }

        return assignments.Count == 0
            ? null
            : $"UPDATE {sql.Quote(entity.StringTokens.Models)} SET {string.Join(", ", assignments)}{GenerateKeyFilter(entity, sql)}";
    }

    /// <summary>
    /// Generates a DELETE (or soft-delete UPDATE) statement.
    /// </summary>
    internal static string GenerateDeleteQuery(NinjadogEntityWithKey entity, SqlGenerationContext sql)
    {
        var table = sql.Quote(entity.StringTokens.Models);
        var statement = sql.SoftDelete
            ? $"UPDATE {table} SET {sql.Quote("IsDeleted")} = 1, "
                + $"{sql.Quote("DeletedAt")} = {DatabaseProviderHelper.GetNowFunction(sql.Provider)}"
            : $"DELETE FROM {table}";

        return statement + GenerateKeyFilter(entity, sql);
    }

    private static string GenerateKeyFilter(NinjadogEntityWithKey entity, SqlGenerationContext sql)
    {
        var key = entity.Properties.GetEntityKey().PascalKey;
        var notDeleted = sql.SoftDelete ? $" AND {sql.Quote("IsDeleted")} = 0" : string.Empty;
        return $" WHERE {sql.Quote(key)} = @{key}{notDeleted}";
    }
}
