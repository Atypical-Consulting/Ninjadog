using Ninjadog.Evolution;
using Ninjadog.Evolution.Migrations;
using Ninjadog.Settings;
using Ninjadog.Templates.CrudWebAPI.Template.Database;
using Shouldly;

namespace Ninjadog.Tests.Evolution;

public class MigrationSqlGeneratorTests
{
    private const string Item = """ "Item": { "properties": { "Id": { "type": "Guid", "isKey": true }, "Name": { "type": "string" } } } """;

    private const string AuthorAndBook =
        """
        "Author": {
          "properties": { "Id": { "type": "int", "isKey": true } },
          "relationships": { "Books": { "relatedEntity": "Book", "relationshipType": "OneToMany" } }
        },
        "Book": { "properties": { "Id": { "type": "long", "isKey": true }, "AuthorId": { "type": "int", "required": true } } }
        """;

    public static TheoryData<string> Providers => ["sqlite", "postgresql", "sqlserver"];

    [Fact]
    public void Generate_NoChanges_ReturnsEmptyList()
    {
        var settings = Settings("sqlite", Item);

        MigrationSqlGenerator.Generate(SchemaDiffer.Compare(settings, settings), settings).ShouldBeEmpty();
    }

    [Theory]
    [MemberData(nameof(Providers))]
    public void Generate_NewEntities_CreatesTheTablesOfTheGeneratedProject(string provider)
    {
        string[] types =
        [
            "string", "int", "long", "float", "double", "decimal", "bool", "Guid", "DateTime", "DateTimeOffset",
            "DateOnly", "TimeOnly", "byte[]", "Status",
        ];
        var columns = types.SelectMany((type, i) => new[]
        {
            $$""" "P{{i}}": { "type": "{{type}}" } """,
            $$""" "R{{i}}": { "type": "{{type}}", "required": true } """,
        });
        var all = $$""" "All": { "properties": { "Id": { "type": "Guid", "isKey": true }, {{string.Join(',', columns)}} } } """;
        var after = Settings(provider, $"{all}, {AuthorAndBook}", softDelete: true, auditing: true);

        var sql = Migrate(Settings(provider, string.Empty, softDelete: true, auditing: true), after);

        var initializer = new DatabaseInitializerTemplate().GenerateOne(after).Content;
        sql.Count.ShouldBe(3);
        sql.ShouldAllBe(statement => Unindent(initializer).Contains(Unindent(statement).TrimEnd(';')));
    }

    [Theory]
    [InlineData("sqlite", "ALTER TABLE [Items] ADD COLUMN [Count] INTEGER NOT NULL DEFAULT 0;")]
    [InlineData("postgresql", "ALTER TABLE \"items\" ADD COLUMN \"count\" INTEGER NOT NULL DEFAULT 0;")]
    [InlineData("sqlserver", "ALTER TABLE [Items] ADD [Count] INT NOT NULL DEFAULT 0;")]
    public void Generate_AddedColumn(string provider, string expected)
    {
        Migrate(Settings(provider, Item), Settings(provider, With("Count", "int", required: true))).ShouldBe([expected]);
    }

    [Theory]
    [InlineData("sqlite", "ALTER TABLE [Items] DROP COLUMN [Count];")]
    [InlineData("postgresql", "ALTER TABLE \"items\" DROP COLUMN \"count\";")]
    [InlineData("sqlserver", "ALTER TABLE [Items] DROP COLUMN [Count];")]
    public void Generate_RemovedColumn(string provider, string expected)
    {
        Migrate(Settings(provider, With("Count", "int")), Settings(provider, Item)).ShouldHaveSingleItem().ShouldEndWith(expected);
    }

    [Theory]
    [InlineData("sqlite", "-- SQLite does not support ALTER COLUMN: the table must be created again.")]
    [InlineData(
        "postgresql",
        "ALTER TABLE \"items\" ALTER COLUMN \"count\" TYPE BIGINT USING \"count\"::BIGINT;\nALTER TABLE \"items\" ALTER COLUMN \"count\" SET NOT NULL;")]
    [InlineData("sqlserver", "ALTER TABLE [Items] ALTER COLUMN [Count] BIGINT NOT NULL;")]
    public void Generate_ChangedColumn(string provider, string expected)
    {
        Migrate(Settings(provider, With("Count", "string")), Settings(provider, With("Count", "long", required: true))).ShouldBe([expected]);
    }

    [Theory]
    [MemberData(nameof(Providers))]
    public void Generate_NewForeignKey_PointsToItsParent(string provider)
    {
        var before = AuthorAndBook.Replace(", \"AuthorId\": { \"type\": \"int\", \"required\": true }", string.Empty);

        var sql = Migrate(Settings(provider, before), Settings(provider, AuthorAndBook)).ShouldHaveSingleItem();

        sql.ShouldContain("fails if the table has rows");
        sql.ShouldEndWith(provider == "postgresql"
            ? "ADD COLUMN \"authorid\" INTEGER NOT NULL REFERENCES \"authors\" (\"id\");"
            : provider == "sqlserver"
                ? "ADD [AuthorId] INT NOT NULL REFERENCES [Authors] ([Id]);"
                : "ADD COLUMN [AuthorId] INTEGER NOT NULL REFERENCES [Authors] ([Id]);");
    }

    [Fact]
    public void Generate_NewRelationshipOnAnExistingColumn_AddsAConstraint()
    {
        var before = AuthorAndBook.Replace("OneToMany", "OneWay");

        Migrate(Settings("postgresql", before), Settings("postgresql", AuthorAndBook))
            .ShouldBe(["ALTER TABLE \"books\" ADD FOREIGN KEY (\"authorid\") REFERENCES \"authors\" (\"id\");"]);
    }

    [Theory]
    [InlineData("sqlite", "DROP TABLE IF EXISTS [Items];")]
    [InlineData("postgresql", "DROP TABLE IF EXISTS \"items\" CASCADE;")]
    [InlineData("sqlserver", "DROP TABLE IF EXISTS [Items];")]
    public void Generate_RemovedEntity_DropsItsTable(string provider, string expected)
    {
        Migrate(Settings(provider, $"{Item}, {AuthorAndBook}"), Settings(provider, AuthorAndBook)).ShouldHaveSingleItem().ShouldEndWith(expected);
    }

    [Theory]
    [MemberData(nameof(Providers))]
    public void Generate_Features_ChangeEveryTable(string provider)
    {
        var off = Settings(provider, Item);
        var on = Settings(provider, Item, softDelete: true, auditing: true);

        var enable = Migrate(off, on);
        var disable = Migrate(on, off);

        enable.Count.ShouldBe(2);
        disable.Count.ShouldBe(2);
        foreach (var column in new[] { "IsDeleted", "DeletedAt", "CreatedAt", "UpdatedAt" })
        {
            var name = DatabaseProviderHelper.Quote(column, provider);
            enable.ShouldContain(sql => sql.Contains($" {name} "));
            disable.ShouldContain(sql => sql.Contains($"DROP COLUMN {name};"));
        }
    }

    [Fact]
    public void Generate_ProviderChanged_OnlyWarns()
    {
        var before = Settings("sqlite", Item);
        var after = Settings("postgresql", With("Count", "int"));

        var operation = MigrationSqlGenerator.Generate(SchemaDiffer.Compare(before, after), after).ShouldHaveSingleItem();

        operation.IsWarning.ShouldBeTrue();
        operation.Description.ShouldContain("sqlite -> postgresql");
        operation.Sql.Split('\n').ShouldAllBe(line => line.StartsWith("--"));
    }

    [Fact]
    public void Generate_ConstraintOnlyChange_ProducesNoOperations()
    {
        var after = Item.Replace("\"type\": \"string\"", "\"type\": \"string\", \"maxLength\": 5");

        Migrate(Settings("sqlite", Item), Settings("sqlite", after)).ShouldBeEmpty();
    }

    private static List<string> Migrate(NinjadogSettings before, NinjadogSettings after)
    {
        return [.. MigrationSqlGenerator.Generate(SchemaDiffer.Compare(before, after), after).Select(operation => operation.Sql)];
    }

    private static string Unindent(string text)
    {
        return string.Join('\n', text.Split('\n').Select(line => line.Trim()));
    }

    private static string With(string property, string type, bool required = false)
    {
        var column = $$""" "{{property}}": { "type": "{{type}}", "required": {{(required ? "true" : "false")}} } """;

        return Item.Replace("\"string\" }", $"\"string\" }}, {column}");
    }

    private static NinjadogSettings Settings(string provider, string entities, bool softDelete = false, bool auditing = false)
    {
        return NinjadogSettings.FromJsonString(
            $$"""
              {
                "config": {
                  "name": "Shop", "version": "1.0.0", "description": "d", "rootNamespace": "Shop",
                  "database": { "provider": "{{provider}}" },
                  "features": { "softDelete": {{(softDelete ? "true" : "false")}}, "auditing": {{(auditing ? "true" : "false")}} }
                },
                "entities": { {{entities}} },
                "enums": { "Status": ["A", "B"] }
              }
              """);
    }
}
