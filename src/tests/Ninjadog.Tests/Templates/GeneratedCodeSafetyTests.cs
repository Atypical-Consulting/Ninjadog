using Ninjadog.Settings;
using Ninjadog.Templates.CrudWebAPI.Template;
using Ninjadog.Templates.CrudWebAPI.Template.Auth;
using Ninjadog.Templates.CrudWebAPI.Template.Database;
using Ninjadog.Templates.CrudWebAPI.Template.Docker;
using Ninjadog.Templates.CrudWebAPI.Template.Endpoints;
using Ninjadog.Templates.CrudWebAPI.Template.IntegrationTests;
using Ninjadog.Templates.CrudWebAPI.Template.Repositories;
using Ninjadog.Tests.Helpers;
using Shouldly;

namespace Ninjadog.Tests.Templates;

public class GeneratedCodeSafetyTests
{
    [Theory]
    [InlineData("sqlite", true)]
    [InlineData("postgresql", false)]
    [InlineData("sqlserver", false)]
    public void ConnectionFactory_RegistersTheGuidHandlerForSqliteOnly(string provider, bool expected)
    {
        var content = new DbConnectionFactoryTemplate().GenerateOne(Settings(provider)).Content;

        content.Contains("new GuidHandler()", StringComparison.Ordinal).ShouldBe(expected);
    }

    [Theory]
    [InlineData("sqlite", "[Order] TEXT")]
    [InlineData("postgresql", "\"order\" TEXT")]
    [InlineData("sqlserver", "[Order] NVARCHAR(MAX)")]
    public void Initializer_QuotesReservedColumnNames(string provider, string column)
    {
        var content = new DatabaseInitializerTemplate().GenerateOne(Settings(provider)).Content;

        content.ShouldContain(column);
    }

    [Fact]
    public void Repository_OnlySortsAndFiltersByKnownColumns()
    {
        var content = new RepositoryTemplate().GenerateMany(Settings("sqlite")).First().Content;

        content.ShouldContain("Columns.TryGetValue(sortBy ?? string.Empty, out var column)");
        content.ShouldContain("Columns.TryGetValue(name, out var column)");
        content.ShouldNotContain("{sortBy}");
    }

    [Fact]
    public void Seeder_EscapesTheValuesOfTheConfiguration()
    {
        var content = new DatabaseSeederTemplate().GenerateOne(Settings("sqlite")).Content;

        content.ShouldContain("Title = \"It's \\\"A\\\" \\\\ B\"");
    }

    [Theory]
    [InlineData("sqlite", null)]
    [InlineData("postgresql", "PostgresException { SqlState: ['2', '2', ..] } => new ProblemDetails")]
    [InlineData("sqlserver", "SqlException { Number: 2628 or 8023 or 8115 or 8152 } => new ProblemDetails")]
    public void Extensions_AnswerABadRequestWhenTheDatabaseCannotStoreAValue(string provider, string? expected)
    {
        var content = new CrudWebApiExtensionsTemplate().GenerateOne(Settings(provider)).Content;

        content.Contains("cannot be stored", StringComparison.Ordinal).ShouldBe(expected is not null);
        content.ShouldContain(expected ?? "ProblemDetails");
    }

    [Fact]
    public void GetByParent_OfAKeyword_HasNoEscapeInTheRoute()
    {
        var settings = NinjadogSettings.FromJsonString(
            """
            {
              "config": { "name": "Shop", "version": "1.0.0", "description": "d", "rootNamespace": "Shop" },
              "entities": {
                "Event": {
                  "properties": { "Id": { "type": "int", "isKey": true } },
                  "relationships": { "Seats": { "relatedEntity": "Seat", "relationshipType": "OneToMany" } }
                },
                "Seat": { "properties": { "Id": { "type": "int", "isKey": true }, "EventId": { "type": "int" } } }
              }
            }
            """);

        new GetByParentEndpointTemplate().GenerateMany(settings).ShouldHaveSingleItem().Content
            .ShouldContain("Get(\"/events/{eventId:int}/seats\")");
    }

    [Fact]
    public void Auth_HasNoSecretInTheGeneratedFiles()
    {
        var settings = TestSettingsFactory.WithAuth("Admin");

        new AuthExtensionsTemplate().GenerateOne(settings).Content
            .ShouldContain("throw new InvalidOperationException(");
        new DockerComposeTemplate().GenerateOne(settings).Content
            .ShouldContain("${JWT_SECRET:?");
    }

    [Fact]
    public void IntegrationTests_UseAValueThatMatchesThePattern()
    {
        var content = new EntityIntegrationTestTemplate().GenerateMany(Settings("sqlite")).First().Content;

        content.ShouldContain("Code = \"AA-111\"");
    }

    [Theory]
    [InlineData(@"^(?=.*[A-Z])(?=.*\d).{8,}$", null)]
    [InlineData("^(?!admin).*$", "test@example.com")]
    [InlineData("(?i)^[a-z]+$", null)]
    [InlineData("^[À-ÿ]+$", null)]
    [InlineData(@"^\r?\n$", null)]
    [InlineData("((a{1000}){1000}){100}", null)]
    [InlineData("^a{2,", null)]
    [InlineData("^(?:a|b)(?<n>c)$", "ac")]
    [InlineData("nested", "test@example.com")]
    [InlineData("^/$", null)]
    public void SampleValue_IsMissingWhenThePatternIsNotSupported(string pattern, string? expected)
    {
        pattern = pattern == "nested" ? new string('(', 5000) + "a" + new string(')', 5000) : pattern;

        SampleValues.Get(new("Code", new("string", IsKey: true, Pattern: pattern)))?.CSharp.Trim('"').ShouldBe(expected);
    }

    [Fact]
    public void SampleValue_IsMissingWhenItWouldBeTooLong()
    {
        SampleValues.Get(new("Code", new("string", MinLength: int.MaxValue))).ShouldBeNull();
    }

    private static NinjadogSettings Settings(string provider)
    {
        return NinjadogSettings.FromJsonString(
            $$$"""
              {
                "config": {
                  "name": "Shop", "version": "1.0.0", "description": "d", "rootNamespace": "Shop", "outputPath": ".",
                  "database": { "provider": "{{{provider}}}" }
                },
                "entities": {
                  "Item": {
                    "properties": {
                      "Id": { "type": "Guid", "isKey": true },
                      "Title": { "type": "string" },
                      "Order": { "type": "string" },
                      "Code": { "type": "string", "required": true, "pattern": "^[A-Z]{2}-\\d{3}$" }
                    },
                    "seedData": [
                      { "Id": "11111111-1111-1111-1111-111111111111", "Title": "It's \"A\" \\ B", "Order": "x", "Code": "AB-123" }
                    ]
                  }
                }
              }
              """);
    }
}
