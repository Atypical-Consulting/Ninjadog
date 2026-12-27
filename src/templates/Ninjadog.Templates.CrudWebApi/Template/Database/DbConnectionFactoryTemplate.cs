namespace Ninjadog.Templates.CrudWebAPI.Template.Database;

/// <summary>
/// This template generates the DbConnectionFactory class, with the Dapper type handlers it registers.
/// </summary>
public sealed class DbConnectionFactoryTemplate
    : NinjadogTemplate
{
    private const string GuidHandler =
        """


        /// <summary>
        /// SQLite has no Guid type: values are stored as lowercase text.
        /// </summary>
        public sealed class GuidHandler : SqlMapper.TypeHandler<Guid>
        {
            public override void SetValue(IDbDataParameter parameter, Guid value)
            {
                parameter.DbType = DbType.String;
                parameter.Value = value.ToString();
            }

            public override Guid Parse(object value)
            {
                return Guid.Parse((string)value);
            }
        }
        """;

    private const string EnumHandler =
        """


        /// <summary>
        /// Dapper.AOT passes the enum itself to the provider, and Npgsql only accepts its number.
        /// </summary>
        public sealed class EnumHandler<T> : SqlMapper.TypeHandler<T>
            where T : struct, Enum
        {
            public override void SetValue(IDbDataParameter parameter, T value)
            {
                parameter.Value = Convert.ToInt32(value);
            }

            public override T Parse(object value)
            {
                return (T)Enum.ToObject(typeof(T), value);
            }
        }
        """;

    /// <inheritdoc />
    public override string Name => "DbConnectionFactory";

    /// <inheritdoc />
    public override NinjadogContentFile GenerateOne(NinjadogSettings ninjadogSettings)
    {
        var config = ninjadogSettings.Config;
        var provider = config.DatabaseProvider;
        var ns = $"{config.RootNamespace}.Database";
        const string fileName = "DbConnectionFactory.cs";

        var (usingDirective, className, connectionType) = DatabaseProviderHelper.GetConnectionFactoryDetails(provider);
        var ensureDatabase = GenerateEnsureDatabase(provider);
        var isSqlite = ensureDatabase.Length == 0;

        List<string> handledTypes = isSqlite ? ["DateTime", "DateTimeOffset", "Guid"] : ["DateTime", "DateTimeOffset"];

        // Native AOT cannot register at runtime: its handlers are module attributes.
        var registrations = config.Aot ? string.Empty : GenerateRegistrations(className, handledTypes);

        // DATETIME loses precision: ask SQL Server for DATETIME2.
        var dateTimeDbType = provider == "sqlserver" ? "\n        parameter.DbType = DbType.DateTime2;" : string.Empty;

        var content =
            $$"""

              using System.Data;
              using System.Globalization;
              using Dapper;
              {{usingDirective}}
              {{GenerateAotRegistrations(ninjadogSettings, handledTypes, ns)}}
              {{WriteFileScopedNamespace(ns)}}

              public interface IDbConnectionFactory
              {
                  public Task<IDbConnection> CreateConnectionAsync();{{(isSqlite ? string.Empty : "\n\n    /// <summary>\n    /// Creates the database when it does not exist yet.\n    /// </summary>\n    public Task EnsureDatabaseAsync();")}}
              }

              public class {{className}}(string connectionString)
                  : IDbConnectionFactory
              {
                  public async Task<IDbConnection> CreateConnectionAsync()
                  {
                      var connection = new {{connectionType}}(connectionString);
                      await connection.OpenAsync();
                      return connection;
                  }{{ensureDatabase}}{{registrations}}
              }

              /// <summary>
              /// Stores every DateTime in UTC. A value without a time zone is read as UTC.
              /// </summary>
              public sealed class DateTimeHandler : SqlMapper.TypeHandler<DateTime>
              {
                  public override void SetValue(IDbDataParameter parameter, DateTime value)
                  {{{dateTimeDbType}}
                      parameter.Value = value.Kind == DateTimeKind.Local
                          ? value.ToUniversalTime()
                          : DateTime.SpecifyKind(value, DateTimeKind.Utc);
                  }

                  public override DateTime Parse(object value)
                  {
                      return DateTime.SpecifyKind(
                          value is string text ? DateTime.Parse(text, CultureInfo.InvariantCulture) : (DateTime)value,
                          DateTimeKind.Utc);
                  }
              }

              /// <summary>
              /// Stores every DateTimeOffset in UTC, so that values compare and sort correctly.
              /// </summary>
              public sealed class DateTimeOffsetHandler : SqlMapper.TypeHandler<DateTimeOffset>
              {
                  public override void SetValue(IDbDataParameter parameter, DateTimeOffset value)
                  {
                      parameter.Value = value.ToUniversalTime();
                  }

                  public override DateTimeOffset Parse(object value)
                  {
                      return value switch
                      {
                          string text => DateTimeOffset.Parse(text, CultureInfo.InvariantCulture),
                          DateTime dateTime => new DateTimeOffset(DateTime.SpecifyKind(dateTime, DateTimeKind.Utc)),
                          _ => (DateTimeOffset)value
                      };
                  }
              }{{(isSqlite ? GuidHandler : string.Empty)}}{{(config.Aot ? EnumHandler : string.Empty)}}
              """;

        return CreateNinjadogContentFile(fileName, content);
    }

    /// <summary>
    /// Dapper.AOT resolves type handlers at build time, from module attributes.
    /// </summary>
    private static string GenerateAotRegistrations(NinjadogSettings settings, List<string> handledTypes, string ns)
    {
        if (!settings.Config.Aot)
        {
            return string.Empty;
        }

        var enums = (settings.Enums?.Keys ?? Enumerable.Empty<string>())
            .Select(e => $"{settings.Config.RootNamespace}.Domain.{e}");

        var attributes = handledTypes
            .Select(t => $"[module: TypeHandler(typeof({t}), typeof({ns}.{t}Handler))]")
            .Concat(enums.Select(e => $"[module: TypeHandler(typeof({e}), typeof({ns}.EnumHandler<{e}>))]"));

        return $"\n{string.Join("\n", attributes)}\n";
    }

    private static string GenerateRegistrations(string className, List<string> handledTypes)
    {
        return $$"""


                     static {{className}}()
                     {
                 {{string.Join("\n", handledTypes.Select(t => $"        Register(new {t}Handler());"))}}
                     }

                     private static void Register<T>(SqlMapper.TypeHandler<T> handler)
                         where T : struct
                     {
                         // Dapper ignores a handler when writing a type that it maps by itself.
                         SqlMapper.RemoveTypeMap(typeof(T));
                         SqlMapper.RemoveTypeMap(typeof(T?));
                         SqlMapper.AddTypeHandler(handler);
                     }
                 """;
    }

    private static string GenerateEnsureDatabase(string provider)
    {
        return provider switch
        {
            "postgresql" =>
                """"


                    public async Task EnsureDatabaseAsync()
                    {
                        try
                        {
                            using var existing = await CreateConnectionAsync();
                        }
                        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.InvalidCatalogName)
                        {
                            var builder = new NpgsqlConnectionStringBuilder(connectionString);
                            var name = builder.Database!.Replace("\"", "\"\"");
                            builder.Database = "postgres";

                            await using var connection = new NpgsqlConnection(builder.ConnectionString);
                            await connection.OpenAsync();
                            await using var command = new NpgsqlCommand($"CREATE DATABASE \"{name}\"", connection);
                            await command.ExecuteNonQueryAsync();
                        }
                    }
                """",
            "sqlserver" =>
                """"


                    public async Task EnsureDatabaseAsync()
                    {
                        // The server answers "login failed" for a missing database, so ask master.
                        var builder = new SqlConnectionStringBuilder(connectionString);
                        var name = builder.InitialCatalog;
                        builder.InitialCatalog = "master";

                        await using var connection = new SqlConnection(builder.ConnectionString);
                        await connection.OpenAsync();
                        await using var command = new SqlCommand(
                            $"IF DB_ID(@name) IS NULL CREATE DATABASE [{name.Replace("]", "]]")}]", connection);
                        command.Parameters.AddWithValue("@name", name);
                        await command.ExecuteNonQueryAsync();
                    }
                """",
            _ => string.Empty
        };
    }
}
