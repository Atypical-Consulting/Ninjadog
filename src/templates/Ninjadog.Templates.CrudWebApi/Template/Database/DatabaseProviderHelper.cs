namespace Ninjadog.Templates.CrudWebAPI.Template.Database;

/// <summary>
/// Centralizes provider-specific database logic: SQL dialects, type mappings and connections.
/// </summary>
internal static class DatabaseProviderHelper
{
    /// <summary>
    /// Quotes an identifier, so that a property named Order or User is not read as a keyword.
    /// PostgreSQL names stay lowercase: the same table answers to a query without quotes.
    /// </summary>
    internal static string Quote(string name, string? provider)
    {
        return provider == "postgresql" ? $"\"{name.ToLowerInvariant()}\"" : $"[{name}]";
    }

    /// <summary>
    /// Returns the SQL function for getting the current UTC timestamp.
    /// </summary>
    internal static string GetNowFunction(string? provider)
    {
        return provider switch
        {
            "postgresql" => "NOW()",
            "sqlserver" => "GETUTCDATE()",
            _ => "datetime('now')"
        };
    }

    /// <summary>
    /// Returns the statement that opens the creation of a table that may already exist.
    /// </summary>
    internal static string GetCreateTable(string tableName, string? provider)
    {
        var table = Quote(tableName, provider);
        return provider == "sqlserver"
            ? $"IF OBJECT_ID(N'{table}', N'U') IS NULL CREATE TABLE {table}"
            : $"CREATE TABLE IF NOT EXISTS {table}";
    }

    /// <summary>
    /// Returns the using directive, factory class name, and connection type for the given provider.
    /// </summary>
    internal static (string UsingDirective, string ClassName, string ConnectionType) GetConnectionFactoryDetails(string? provider)
    {
        return provider switch
        {
            "postgresql" => ("using Npgsql;", "NpgsqlConnectionFactory", "NpgsqlConnection"),
            "sqlserver" => ("using Microsoft.Data.SqlClient;", "SqlServerConnectionFactory", "SqlConnection"),
            _ => ("using Microsoft.Data.Sqlite;", "SqliteConnectionFactory", "SqliteConnection")
        };
    }

    /// <summary>
    /// Returns the pattern of the exception for a duplicate key or a broken foreign key.
    /// </summary>
    internal static string GetConflictPattern(string? provider)
    {
        return provider switch
        {
            "postgresql" => "PostgresException { SqlState: PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.ForeignKeyViolation }",
            "sqlserver" => "SqlException { Number: 547 or 2601 or 2627 }",
            _ => "SqliteException { SqliteErrorCode: 19 }"
        };
    }

    /// <summary>
    /// Returns the pattern of the exception for a value that the column cannot store, or null when there is none.
    /// </summary>
    internal static string? GetInvalidDataPattern(string? provider)
    {
        return provider switch
        {
            "postgresql" => "PostgresException { SqlState: ['2', '2', ..] }",
            "sqlserver" => "SqlException { Number: 2628 or 8023 or 8115 or 8152 }",
            _ => null
        };
    }

    /// <summary>
    /// Returns the connection string for local development. It matches the generated docker-compose.yml.
    /// </summary>
    internal static string GetConnectionString(string projectName, string? provider, string? host = null)
    {
        var database = CSharp.Slug(projectName);

        return provider switch
        {
            "postgresql" => $"Host={host ?? "localhost"};Port=5432;Database={database};Username=postgres;Password=postgres",
            "sqlserver" => $"Server={host ?? "localhost"};Database={database};User Id=sa;Password=Your_Strong_Password123;TrustServerCertificate=True",
            _ => $"Data Source={(host is null ? "." : "/app/data")}/{projectName}.db"
        };
    }

    /// <summary>
    /// Maps a configured type name to a database column type. An unknown type is an enum.
    /// </summary>
    /// <param name="typeName">The configured type name.</param>
    /// <param name="provider">The database provider.</param>
    /// <param name="indexed">Whether the column is a key: SQL Server cannot index NVARCHAR(MAX).</param>
    internal static string MapToDbType(string typeName, string? provider, bool indexed = false)
    {
        var (sqlite, postgresql, sqlserver) = CSharp.TypeName(typeName) switch
        {
            "string" => ("TEXT", "TEXT", indexed ? "NVARCHAR(450)" : "NVARCHAR(MAX)"),
            "int" => ("INTEGER", "INTEGER", "INT"),
            "long" => ("INTEGER", "BIGINT", "BIGINT"),
            "float" => ("REAL", "REAL", "REAL"),
            "double" => ("REAL", "DOUBLE PRECISION", "FLOAT"),
            "decimal" => ("REAL", "NUMERIC", "DECIMAL(18,2)"),
            "bool" => ("INTEGER", "BOOLEAN", "BIT"),
            "Guid" => ("CHAR(36)", "UUID", "UNIQUEIDENTIFIER"),
            "DateTime" => ("TEXT", "TIMESTAMPTZ", "DATETIME2"),
            "DateTimeOffset" => ("TEXT", "TIMESTAMPTZ", "DATETIMEOFFSET"),
            "DateOnly" => ("TEXT", "DATE", "DATE"),
            "TimeOnly" => ("TEXT", "TIME", "TIME"),
            "byte[]" => ("BLOB", "BYTEA", "VARBINARY(MAX)"),
            _ => ("INTEGER", "INTEGER", "INT")
        };

        return provider switch
        {
            "postgresql" => postgresql,
            "sqlserver" => sqlserver,
            _ => sqlite
        };
    }
}
