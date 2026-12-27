using System.Globalization;

namespace Ninjadog.Templates.CrudWebAPI.Template.Database;

/// <summary>
/// This template generates a DatabaseSeeder class that inserts seed data into the database.
/// </summary>
public sealed class DatabaseSeederTemplate : NinjadogTemplate
{
    /// <inheritdoc />
    public override string Name => "DatabaseSeeder";

    /// <inheritdoc />
    public override NinjadogContentFile GenerateOne(NinjadogSettings ninjadogSettings)
    {
        var rootNamespace = ninjadogSettings.Config.RootNamespace;
        var config = ninjadogSettings.Config;
        var ns = $"{rootNamespace}.Database";
        const string fileName = "DatabaseSeeder.cs";

        var entitiesWithSeed = ninjadogSettings.Entities.FromKeys()
            .ParentsFirst()
            .Where(e => e.SeedData is { Count: > 0 })
            .ToList();

        if (entitiesWithSeed.Count == 0)
        {
            return NinjadogContentFile.Empty;
        }

        var inserts = entitiesWithSeed.SelectMany(e => GenerateInserts(e, config));

        var content =
            $$"""

              using Dapper;

              {{WriteFileScopedNamespace(ns)}}
              {{(config.Aot ? "\n[DapperAot]" : string.Empty)}}
              public partial class DatabaseSeeder(IDbConnectionFactory connectionFactory)
              {
                  public async Task SeedAsync()
                  {
                      using var connection = await connectionFactory.CreateConnectionAsync();

              {{string.Join("\n\n", inserts)}}
                  }
              }
              """;

        return CreateNinjadogContentFile(fileName, content);
    }

    private static IEnumerable<string> GenerateInserts(NinjadogEntityWithKey entity, NinjadogConfiguration config)
    {
        var provider = config.DatabaseProvider;
        var properties = entity.Properties.FromKeys();
        var table = Quote(entity.StringTokens.Models);
        var key = entity.Properties.GetEntityKey();

        foreach (var row in entity.SeedData!)
        {
            var cells = row
                .Select(cell => (Property: properties.First(p => p.Key == cell.Key), cell.Value))
                .Select(cell => (Name: cell.Property.PascalKey, Value: FormatValue(cell.Property, cell.Value)))
                .Where(cell => cell.Value is not null)
                .ToList();

            var columns = cells.Select(c => Quote(c.Name)).ToList();
            var values = cells.Select(c => $"@{c.Name}").ToList();

            if (config.Auditing)
            {
                var now = DatabaseProviderHelper.GetNowFunction(provider);
                columns.AddRange([Quote("CreatedAt"), Quote("UpdatedAt")]);
                values.AddRange([now, now]);
            }

            var insert = $"INSERT INTO {table} ({string.Join(", ", columns)}) VALUES ({string.Join(", ", values)})";
            var sql = provider switch
            {
                "sqlserver" when entity.HasDatabaseKey() =>
                    $"IF NOT EXISTS (SELECT 1 FROM {table} WHERE {Quote(key.PascalKey)} = @{key.PascalKey}) "
                    + $"BEGIN SET IDENTITY_INSERT {table} ON; {insert}; SET IDENTITY_INSERT {table} OFF; END",
                "sqlserver" =>
                    $"IF NOT EXISTS (SELECT 1 FROM {table} WHERE {Quote(key.PascalKey)} = @{key.PascalKey}) {insert}",
                _ => $"{insert} ON CONFLICT DO NOTHING"
            };

            yield return $$"""
                                   await connection.ExecuteAsync(
                                       {{CSharp.Literal(sql)}},
                                       new { {{string.Join(", ", cells.Select(c => $"{c.Name} = {c.Value}"))}} });
                           """;
        }

        if (provider == "postgresql" && entity.HasDatabaseKey())
        {
            // Rows with an explicit key do not move the sequence.
            var sql = $"SELECT setval(pg_get_serial_sequence('{table}', '{key.PascalKey.ToLowerInvariant()}'), "
                + $"(SELECT MAX({Quote(key.PascalKey)}) FROM {table}))";

            yield return $"        await connection.ExecuteAsync({CSharp.Literal(sql)});";
        }

        string Quote(string name) => DatabaseProviderHelper.Quote(name, provider);
    }

    /// <summary>
    /// Formats a seed value as a C# expression of the property type, or null when the cell is empty.
    /// </summary>
    private static string? FormatValue(NinjadogEntityPropertyWithKey property, object value)
    {
        var type = CSharp.TypeName(property.Type);
        var text = value switch
        {
            bool b => b ? "true" : "false",
            _ => Convert.ToString(value, CultureInfo.InvariantCulture)!
        };

        if (text == "null" || (text.Length == 0 && type != "string"))
        {
            return null;
        }

        return type switch
        {
            "string" => CSharp.Literal(text),
            "int" => int.Parse(text, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture),
            "long" => long.Parse(text, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture) + "L",
            "float" or "double" => double.Parse(text, CultureInfo.InvariantCulture).ToString("R", CultureInfo.InvariantCulture)
                + (type == "float" ? "f" : "d"),
            "decimal" => decimal.Parse(text, NumberStyles.Number, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture) + "m",
            "bool" => text == "1" || text.Equals("true", StringComparison.OrdinalIgnoreCase) ? "true" : "false",
            "Guid" => $"new Guid(\"{Guid.Parse(text)}\")",
            "DateTime" or "DateTimeOffset" => $"{type}.Parse({CSharp.Literal(text)}, System.Globalization.CultureInfo.InvariantCulture, "
                + "System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal)",
            "DateOnly" or "TimeOnly" => $"{type}.Parse({CSharp.Literal(text)}, System.Globalization.CultureInfo.InvariantCulture)",
            "byte[]" => $"Convert.FromBase64String({CSharp.Literal(text)})",

            // An enum value is given by name or by number.
            _ => int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number)
                ? $"({type}){number.ToString(CultureInfo.InvariantCulture)}"
                : $"{type}.{text}"
        };
    }
}
