using Ninjadog.Settings;
using Ninjadog.Settings.Config;
using Ninjadog.Settings.Entities;
using Ninjadog.Settings.Entities.Properties;
using Ninjadog.Settings.Validation;

namespace Ninjadog.Tests.Validation;

public class SemanticValidationTests
{
    [Fact]
    public void NINJ001_EntityWithOneKey_NoError()
    {
        var props = new NinjadogEntityProperties
        {
            { "Id", new NinjadogEntityProperty("Guid", IsKey: true) },
            { "Name", new NinjadogEntityProperty("string") }
        };

        var settings = CreateSettings(new Dictionary<string, NinjadogEntity>
        {
            { "TodoItem", CreateEntity(props) }
        });

        var result = SemanticValidator.Validate(settings);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == "NINJ001");
    }

    [Fact]
    public void NINJ001_EntityWithNoKey_ReturnsError()
    {
        var props = new NinjadogEntityProperties
        {
            { "Name", new NinjadogEntityProperty("string") }
        };

        var settings = CreateSettings(new Dictionary<string, NinjadogEntity>
        {
            { "TodoItem", CreateEntity(props) }
        });

        var result = SemanticValidator.Validate(settings);
        Assert.Contains(result.Diagnostics, d => d.Code == "NINJ001");
        Assert.False(result.IsValid);
    }

    [Fact]
    public void NINJ001_EntityWithMultipleKeys_ReturnsError()
    {
        var props = new NinjadogEntityProperties
        {
            { "Id", new NinjadogEntityProperty("Guid", IsKey: true) },
            { "Code", new NinjadogEntityProperty("string", IsKey: true) }
        };

        var settings = CreateSettings(new Dictionary<string, NinjadogEntity>
        {
            { "TodoItem", CreateEntity(props) }
        });

        var result = SemanticValidator.Validate(settings);
        Assert.Contains(result.Diagnostics, d => d.Code == "NINJ001");
    }

    [Fact]
    public void NINJ002_ValidRelationship_NoError()
    {
        var orderProps = new NinjadogEntityProperties
        {
            { "Id", new NinjadogEntityProperty("Guid", IsKey: true) }
        };
        var customerProps = new NinjadogEntityProperties
        {
            { "Id", new NinjadogEntityProperty("Guid", IsKey: true) }
        };
        var rels = new NinjadogEntityRelationships
        {
            { "Customer", new NinjadogEntityRelationship("Customer", NinjadogEntityRelationshipType.OneToMany) }
        };

        var settings = CreateSettings(new Dictionary<string, NinjadogEntity>
        {
            { "Order", CreateEntity(orderProps, rels) },
            { "Customer", CreateEntity(customerProps) }
        });

        var result = SemanticValidator.Validate(settings);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == "NINJ002");
    }

    [Fact]
    public void NINJ002_InvalidRelatedEntity_ReturnsError()
    {
        var props = new NinjadogEntityProperties
        {
            { "Id", new NinjadogEntityProperty("Guid", IsKey: true) }
        };
        var rels = new NinjadogEntityRelationships
        {
            { "Customer", new NinjadogEntityRelationship("NonExistent", NinjadogEntityRelationshipType.OneToMany) }
        };

        var settings = CreateSettings(new Dictionary<string, NinjadogEntity>
        {
            { "Order", CreateEntity(props, rels) }
        });

        var result = SemanticValidator.Validate(settings);
        Assert.Contains(result.Diagnostics, d => d.Code == "NINJ002");
    }

    [Fact]
    public void NINJ003_ValidSeedDataFields_NoError()
    {
        var props = new NinjadogEntityProperties
        {
            { "Id", new NinjadogEntityProperty("Guid", IsKey: true) },
            { "Name", new NinjadogEntityProperty("string") }
        };
        var seedData = new List<Dictionary<string, object>>
        {
            new() { { "Id", "550e8400-e29b-41d4-a716-446655440000" }, { "Name", "Test" } }
        };

        var settings = CreateSettings(new Dictionary<string, NinjadogEntity>
        {
            { "TodoItem", CreateEntity(props, seedData: seedData) }
        });

        var result = SemanticValidator.Validate(settings);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == "NINJ003");
    }

    [Fact]
    public void NINJ003_InvalidSeedDataField_ReturnsError()
    {
        var props = new NinjadogEntityProperties
        {
            { "Id", new NinjadogEntityProperty("Guid", IsKey: true) },
            { "Name", new NinjadogEntityProperty("string") }
        };
        var seedData = new List<Dictionary<string, object>>
        {
            new() { { "Id", "550e8400-e29b-41d4-a716-446655440000" }, { "NonExistentField", "Test" } }
        };

        var settings = CreateSettings(new Dictionary<string, NinjadogEntity>
        {
            { "TodoItem", CreateEntity(props, seedData: seedData) }
        });

        var result = SemanticValidator.Validate(settings);
        Assert.Contains(result.Diagnostics, d => d.Code == "NINJ003");
    }

    [Fact]
    public void NINJ004_MatchingTypes_NoWarning()
    {
        var props = new NinjadogEntityProperties
        {
            { "Id", new NinjadogEntityProperty("Guid", IsKey: true) },
            { "Name", new NinjadogEntityProperty("string") },
            { "Count", new NinjadogEntityProperty("int") }
        };
        var seedData = new List<Dictionary<string, object>>
        {
            new() { { "Id", "550e8400-e29b-41d4-a716-446655440000" }, { "Name", "Test" }, { "Count", 5 } }
        };

        var settings = CreateSettings(new Dictionary<string, NinjadogEntity>
        {
            { "TodoItem", CreateEntity(props, seedData: seedData) }
        });

        var result = SemanticValidator.Validate(settings);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == "NINJ004");
    }

    [Fact]
    public void NINJ004_MismatchedType_ReturnsError()
    {
        var props = new NinjadogEntityProperties
        {
            { "Id", new NinjadogEntityProperty("Guid", IsKey: true) },
            { "Count", new NinjadogEntityProperty("int") }
        };
        var seedData = new List<Dictionary<string, object>>
        {
            new() { { "Id", "550e8400-e29b-41d4-a716-446655440000" }, { "Count", "not-a-number" } }
        };

        var settings = CreateSettings(new Dictionary<string, NinjadogEntity>
        {
            { "TodoItem", CreateEntity(props, seedData: seedData) }
        });

        var result = SemanticValidator.Validate(settings);
        Assert.Contains(result.Diagnostics, d => d.Code == "NINJ004" && d.Severity == ValidationSeverity.Error);
    }

    [Fact]
    public void NINJ005_BuiltInType_NoError()
    {
        var props = new NinjadogEntityProperties
        {
            { "Id", new NinjadogEntityProperty("Guid", IsKey: true) },
            { "Name", new NinjadogEntityProperty("string") },
            { "Tags", new NinjadogEntityProperty("byte[]") }
        };

        var settings = CreateSettings(new Dictionary<string, NinjadogEntity>
        {
            { "TodoItem", CreateEntity(props) }
        });

        var result = SemanticValidator.Validate(settings);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == "NINJ005");
    }

    [Fact]
    public void NINJ005_CustomTypeInEnums_NoError()
    {
        var props = new NinjadogEntityProperties
        {
            { "Id", new NinjadogEntityProperty("Guid", IsKey: true) },
            { "Status", new NinjadogEntityProperty("Status") }
        };
        var enums = new Dictionary<string, List<string>>
        {
            { "Status", ["Active", "Inactive"] }
        };

        var settings = CreateSettings(
            new Dictionary<string, NinjadogEntity>
            {
                { "TodoItem", CreateEntity(props) }
            },
            enums);

        var result = SemanticValidator.Validate(settings);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == "NINJ005");
    }

    [Fact]
    public void NINJ005_UnknownType_ReturnsError()
    {
        var props = new NinjadogEntityProperties
        {
            { "Id", new NinjadogEntityProperty("Guid", IsKey: true) },
            { "Status", new NinjadogEntityProperty("UnknownType") }
        };

        var settings = CreateSettings(new Dictionary<string, NinjadogEntity>
        {
            { "TodoItem", CreateEntity(props) }
        });

        var result = SemanticValidator.Validate(settings);
        Assert.Contains(result.Diagnostics, d => d.Code == "NINJ005");
    }

    [Fact]
    public void NINJ006_MinLengthExceedsMaxLength_ReturnsError()
    {
        var props = new NinjadogEntityProperties
        {
            { "Id", new NinjadogEntityProperty("Guid", IsKey: true) },
            { "Name", new NinjadogEntityProperty("string", MinLength: 100, MaxLength: 10) }
        };

        var settings = CreateSettings(new Dictionary<string, NinjadogEntity>
        {
            { "TodoItem", CreateEntity(props) }
        });

        var result = SemanticValidator.Validate(settings);
        Assert.Contains(result.Diagnostics, d => d.Code == "NINJ006");
    }

    [Fact]
    public void NINJ006_ValidLengthRange_NoError()
    {
        var props = new NinjadogEntityProperties
        {
            { "Id", new NinjadogEntityProperty("Guid", IsKey: true) },
            { "Name", new NinjadogEntityProperty("string", MinLength: 1, MaxLength: 200) }
        };

        var settings = CreateSettings(new Dictionary<string, NinjadogEntity>
        {
            { "TodoItem", CreateEntity(props) }
        });

        var result = SemanticValidator.Validate(settings);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == "NINJ006");
    }

    [Fact]
    public void NINJ007_MinExceedsMax_ReturnsError()
    {
        var props = new NinjadogEntityProperties
        {
            { "Id", new NinjadogEntityProperty("Guid", IsKey: true) },
            { "Priority", new NinjadogEntityProperty("int", Min: 10, Max: 1) }
        };

        var settings = CreateSettings(new Dictionary<string, NinjadogEntity>
        {
            { "TodoItem", CreateEntity(props) }
        });

        var result = SemanticValidator.Validate(settings);
        Assert.Contains(result.Diagnostics, d => d.Code == "NINJ007");
    }

    [Fact]
    public void NINJ007_ValidRange_NoError()
    {
        var props = new NinjadogEntityProperties
        {
            { "Id", new NinjadogEntityProperty("Guid", IsKey: true) },
            { "Priority", new NinjadogEntityProperty("int", Min: 1, Max: 10) }
        };

        var settings = CreateSettings(new Dictionary<string, NinjadogEntity>
        {
            { "TodoItem", CreateEntity(props) }
        });

        var result = SemanticValidator.Validate(settings);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == "NINJ007");
    }

    [Fact]
    public void NINJ010_UniqueSeedDataKeys_NoWarning()
    {
        var props = new NinjadogEntityProperties
        {
            { "Id", new NinjadogEntityProperty("Guid", IsKey: true) },
            { "Name", new NinjadogEntityProperty("string") }
        };
        var seedData = new List<Dictionary<string, object>>
        {
            new() { { "Id", "aaa" }, { "Name", "First" } },
            new() { { "Id", "bbb" }, { "Name", "Second" } }
        };

        var settings = CreateSettings(new Dictionary<string, NinjadogEntity>
        {
            { "TodoItem", CreateEntity(props, seedData: seedData) }
        });

        var result = SemanticValidator.Validate(settings);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == "NINJ010");
    }

    [Fact]
    public void NINJ010_DuplicateSeedDataKeys_ReturnsWarning()
    {
        var props = new NinjadogEntityProperties
        {
            { "Id", new NinjadogEntityProperty("Guid", IsKey: true) },
            { "Name", new NinjadogEntityProperty("string") }
        };
        var seedData = new List<Dictionary<string, object>>
        {
            new() { { "Id", "same-key" }, { "Name", "First" } },
            new() { { "Id", "same-key" }, { "Name", "Second" } }
        };

        var settings = CreateSettings(new Dictionary<string, NinjadogEntity>
        {
            { "TodoItem", CreateEntity(props, seedData: seedData) }
        });

        var result = SemanticValidator.Validate(settings);
        Assert.Contains(result.Diagnostics, d => d.Code == "NINJ010" && d.Severity == ValidationSeverity.Warning);
    }

    [Fact]
    public void Validate_ValidSettings_ReturnsNoErrors()
    {
        var props = new NinjadogEntityProperties
        {
            { "Id", new NinjadogEntityProperty("Guid", IsKey: true) },
            { "Name", new NinjadogEntityProperty("string", Required: true, MinLength: 1, MaxLength: 200) },
            { "Priority", new NinjadogEntityProperty("int", Min: 1, Max: 5) }
        };

        var settings = CreateSettings(new Dictionary<string, NinjadogEntity>
        {
            { "TodoItem", CreateEntity(props) }
        });

        var result = SemanticValidator.Validate(settings);
        Assert.True(result.IsValid);
        Assert.Empty(result.Errors);
    }

    [Fact]
    public void SchemaValidationResult_ErrorsAndWarnings_FilterCorrectly()
    {
        var diagnostics = new List<ValidationDiagnostic>
        {
            new("NINJ001", "Error message", ValidationSeverity.Error, "$"),
            new("NINJ008", "Warning message", ValidationSeverity.Warning, "$"),
            new("NINJ009", "Another warning", ValidationSeverity.Warning, "$")
        };

        var result = new SchemaValidationResult(false, diagnostics);

        Assert.Single(result.Errors);
        Assert.Equal(2, result.Warnings.Count);
    }

    [Theory]
    [InlineData("In Progress")]
    [InlineData("1st")]
    [InlineData("class")]
    [InlineData("A\n")]
    [InlineData("A } class B {")]
    [InlineData("../A")]
    [InlineData("")]
    public void NINJ011_BadIdentifier_IsAnErrorEverywhere(string name)
    {
        var id = new NinjadogEntityProperty("Guid", IsKey: true);
        var good = CreateSettings(new() { ["Item"] = CreateEntity(new() { ["Id"] = id }) });

        NinjadogSettings[] settings =
        [
            good with { Config = good.Config with { RootNamespace = $"App.{name}" } },
            CreateSettings(new() { [name] = CreateEntity(new() { ["Id"] = id }) }),
            CreateSettings(new() { ["Item"] = CreateEntity(new() { ["Id"] = id, [name] = new("string") }) }),
            CreateSettings(enums: new() { [name] = ["A"] }),
            CreateSettings(enums: new() { ["Status"] = [name] }),
        ];

        Assert.True(SemanticValidator.Validate(good).IsValid);
        Assert.All(settings, s => Assert.Contains(SemanticValidator.Validate(s).Errors, d => d.Code == "NINJ011"));
    }

    [Theory]
    [InlineData("my-app", true)]
    [InlineData("My.App_2", true)]
    [InlineData("My App", false)]
    [InlineData("../App", false)]
    [InlineData("App.", false)]
    [InlineData("App\n", false)]
    [InlineData("", false)]
    public void NINJ011_ProjectName_MustBeSafeInAPath(string name, bool valid)
    {
        var settings = CreateSettings();

        var result = SemanticValidator.Validate(settings with { Config = settings.Config with { Name = name } });

        Assert.Equal(valid, result.IsValid);
    }

    [Theory]
    [InlineData("Column", "Columns", "Status")]
    [InlineData("Item", "ITEM", "Status")]
    [InlineData("Item", "Order", "Item")]
    public void NINJ012_NamesThatShareAFile_AreErrors(string first, string second, string enumName)
    {
        var entity = CreateEntity(new() { ["Id"] = new("Guid", IsKey: true) });

        var result = SemanticValidator.Validate(CreateSettings(new() { [first] = entity, [second] = entity }, new() { [enumName] = ["A"] }));

        Assert.Single(result.Errors, d => d.Code == "NINJ012");
    }

    [Theory]
    [InlineData("name", "Name")]
    [InlineData("Item", "Other")]
    [InlineData("isDeleted", "Other")]
    public void NINJ013_MemberNameTakenTwice_IsAnError(string first, string second)
    {
        var settings = CreateSettings(new()
        {
            ["Item"] = CreateEntity(new() { ["Id"] = new("Guid", IsKey: true), [first] = new("string"), [second] = new("string") }),
        });

        var result = SemanticValidator.Validate(settings with { Config = settings.Config with { SoftDelete = true } });

        Assert.Single(result.Errors, d => d.Code == "NINJ013");
    }

    [Fact]
    public void NINJ014_ConstraintThatDoesNotFitTheType_IsAnError()
    {
        NinjadogEntityProperty[] properties =
        [
            new("int", MaxLength: 3),
            new("Guid", Pattern: "a"),
            new("string", Min: 1),
            new("string", Pattern: "["),
        ];

        Assert.All(properties, property => Assert.Contains(
            SemanticValidator.Validate(CreateSettings(new() { ["Item"] = CreateEntity(new() { ["Name"] = property }) })).Errors,
            d => d.Code == "NINJ014"));
    }

    [Theory]
    [InlineData("List<string>")]
    [InlineData("string?")]
    [InlineData("Item")]
    [InlineData("List<int>; //>")]
    public void NINJ005_TypeWithoutAColumn_IsAnError(string type)
    {
        var settings = CreateSettings(new() { ["Item"] = CreateEntity(new() { ["Name"] = new(type) }) });

        Assert.Contains(SemanticValidator.Validate(settings).Errors, d => d.Code == "NINJ005");
    }

    [Fact]
    public void NINJ005_ByteArrayWithAot_IsAnError()
    {
        var settings = CreateSettings(new() { ["Item"] = CreateEntity(new() { ["Id"] = new("Guid", IsKey: true), ["Data"] = new("byte[]") }) });

        Assert.True(SemanticValidator.Validate(settings).IsValid);
        Assert.Contains(
            SemanticValidator.Validate(settings with { Config = settings.Config with { Aot = true } }).Errors,
            d => d.Code == "NINJ005");
    }

    [Theory]
    [InlineData("Task", true)]
    [InlineData("Message", true)]
    [InlineData("User", true)]
    [InlineData("Test", true)] // first segment of the root namespace
    [InlineData("OrderDto", true)]
    [InlineData("ItemDto", false)] // the DTO of Item
    [InlineData("IItemService", false)]
    [InlineData("Http", false)]
    [InlineData("DateTime", false)]
    public void NINJ015_EntityNamedLikeSomethingTheGeneratedCodeUses_IsAnError(string name, bool valid)
    {
        var entity = CreateEntity(new() { ["Id"] = new("Guid", IsKey: true) });

        var result = SemanticValidator.Validate(CreateSettings(new() { ["Item"] = entity, [name] = entity }));

        Assert.Equal(valid, result.Errors.All(d => d.Code != "NINJ015"));
    }

    [Theory]
    [InlineData("int", "007", true)]
    [InlineData("int", "1.5", false)]
    [InlineData("int", "3000000000", false)]
    [InlineData("long", "3000000000", true)]
    [InlineData("double", "1e400", false)]
    [InlineData("decimal", "1.50", true)]
    [InlineData("bool", "yes", false)]
    [InlineData("Guid", "1", false)]
    [InlineData("DateTime", "2024-02-30", false)]
    [InlineData("DateOnly", "2024-02-29", true)]
    [InlineData("TimeOnly", "25:00", false)]
    [InlineData("byte[]", "AQID", true)]
    [InlineData("byte[]", "?", false)]
    [InlineData("Status", "Active", true)]
    [InlineData("Status", "1", true)]
    [InlineData("Status", "2", false)]
    [InlineData("Status", "Unknown", false)]
    public void NINJ004_SeedValue_MustBeAValueOfTheType(string type, string value, bool valid)
    {
        var entity = CreateEntity(
            new() { ["Id"] = new("int", IsKey: true), ["Value"] = new(type) },
            seedData: [new() { ["Id"] = 1, ["Value"] = value }]);

        var result = SemanticValidator.Validate(CreateSettings(new() { ["Item"] = entity }, new() { ["Status"] = ["Active", "Done"] }));

        Assert.Equal(valid, result.Errors.All(d => d.Code != "NINJ004"));
    }

    [Fact]
    public void NINJ004_SeedRowWithoutKeyOrRequiredValue_IsAnError()
    {
        var entity = CreateEntity(
            new() { ["Id"] = new("int", IsKey: true), ["Name"] = new("string", Required: true), ["Note"] = new("string") },
            seedData: [[]]);

        Assert.Equal(2, SemanticValidator.Validate(CreateSettings(new() { ["Item"] = entity })).Errors.Count(d => d.Code == "NINJ004"));
    }

    [Theory]
    [InlineData("int", 1.5, false)]
    [InlineData("int", 3000000000, false)]
    [InlineData("long", 3000000000, true)]
    [InlineData("decimal", 0.01, true)]
    public void NINJ014_Limit_MustBeAValueOfTheType(string type, double min, bool valid)
    {
        var entity = CreateEntity(new() { ["Id"] = new("int", IsKey: true), ["Value"] = new(type, Min: (decimal)min) });

        Assert.Equal(valid, SemanticValidator.Validate(CreateSettings(new() { ["Item"] = entity })).IsValid);
    }

    [Theory]
    [InlineData("OrderId", "Guid", NinjadogEntityRelationshipType.OneToMany, null)]
    [InlineData("orderId", "guid", NinjadogEntityRelationshipType.OneToOne, null)]
    [InlineData("OrderId", "int", NinjadogEntityRelationshipType.OneToMany, ValidationSeverity.Error)]
    [InlineData("Name", "string", NinjadogEntityRelationshipType.OneToMany, ValidationSeverity.Warning)]
    [InlineData("OrderId", "Guid", NinjadogEntityRelationshipType.ManyToMany, ValidationSeverity.Warning)]
    public void NINJ016_RelationshipWithoutUsableForeignKey_IsReported(
        string property, string type, NinjadogEntityRelationshipType relationship, ValidationSeverity? expected)
    {
        var settings = CreateSettings(new()
        {
            ["Order"] = CreateEntity(new() { ["Id"] = new("Guid", IsKey: true) }, new() { ["Lines"] = new("Line", relationship) }),
            ["Line"] = CreateEntity(new() { ["Id"] = new("Guid", IsKey: true), [property] = new(type) }),
        });

        Assert.Equal(expected, SemanticValidator.Validate(settings).Diagnostics.SingleOrDefault(d => d.Code == "NINJ016")?.Severity);
    }

    [Theory]
    [InlineData("sqlite", 0)]
    [InlineData("postgresql", 2)]
    [InlineData("sqlserver", 2)]
    public void NINJ017_RelationshipCycle_IsAnErrorWhenTheTablesCannotBeCreated(string provider, int errors)
    {
        var key = new NinjadogEntityProperty("int", IsKey: true);
        var settings = CreateSettings(new()
        {
            ["A"] = CreateEntity(new() { ["Id"] = key, ["BId"] = new("int") }, new() { ["Bs"] = new("B", NinjadogEntityRelationshipType.OneToMany) }),
            ["B"] = CreateEntity(new() { ["Id"] = key, ["AId"] = new("int") }, new() { ["As"] = new("A", NinjadogEntityRelationshipType.OneToMany) }),
            ["Tree"] = CreateEntity(new() { ["Id"] = key, ["TreeId"] = new("int") }, new() { ["Trees"] = new("Tree", NinjadogEntityRelationshipType.OneToMany) }),
        });

        var result = SemanticValidator.Validate(settings with { Config = settings.Config with { DatabaseProvider = provider } });

        Assert.Equal(errors, result.Errors.Count(d => d.Code == "NINJ017"));
    }

    [Theory]
    [InlineData("Acme.Shop", true)]
    [InlineData("Shop.Database", true)]
    [InlineData("Acme.System", false)]
    [InlineData("Acme.Task.Api", false)]
    public void NINJ015_NamespaceThatHidesAType_IsAnError(string rootNamespace, bool valid)
    {
        var settings = CreateSettings();

        var result = SemanticValidator.Validate(settings with { Config = settings.Config with { RootNamespace = rootNamespace } });

        Assert.Equal(valid, result.IsValid);
    }

    [Fact]
    public void NINJ001_KeyTypeWithoutARoute_IsAnError()
    {
        var settings = CreateSettings(new() { ["Item"] = CreateEntity(new() { ["Id"] = new("byte[]", IsKey: true) }) });

        Assert.Contains(SemanticValidator.Validate(settings).Errors, d => d.Code == "NINJ001");
    }

    [Theory]
    [InlineData("Name", "CategoryName", true)]
    [InlineData("Name", "CategoryId", true)]
    [InlineData("name", "categoryName", true)]
    [InlineData("CategoryCode", "CategoryCode", true)]
    [InlineData("CategoryCode", "CategoryCategoryCode", false)]
    [InlineData("Name", "Name", false)]
    public void ForeignKey_HasTheNameOfTheParentAndOfItsKey(string key, string property, bool expected)
    {
        var parent = CreateEntity(new() { [key] = new("string", IsKey: true) });
        var child = CreateEntity(new() { ["Id"] = new("int", IsKey: true), [property] = new("string") });

        Assert.Equal(expected ? property : null, ForeignKeys.Find("Category", parent, child));
    }

    [Fact]
    public void NINJ016_ForeignKeyOfTwoParents_IsAnError()
    {
        var relationships = new NinjadogEntityRelationships { ["Lines"] = new("Line", NinjadogEntityRelationshipType.OneToMany) };
        var settings = CreateSettings(new()
        {
            ["Order"] = CreateEntity(new() { ["OrderItemId"] = new("int", IsKey: true) }, relationships),
            ["OrderItem"] = CreateEntity(new() { ["Id"] = new("int", IsKey: true) }, relationships),
            ["Line"] = CreateEntity(new() { ["Id"] = new("int", IsKey: true), ["OrderItemId"] = new("int") }),
        });

        Assert.Contains("both 'Order' and 'OrderItem'", Assert.Single(SemanticValidator.Validate(settings).Errors).Message);
    }

    [Theory]
    [InlineData("Guid", "6F1C0A52-3F0E-4D53-9A55-0C4F6D1B7E01", "6f1c0a52-3f0e-4d53-9a55-0c4f6d1b7e01", true)]
    [InlineData("int", "1", "2", false)]
    public void NINJ004_SeedRowWithoutItsParent_IsAnError(string type, string key, string reference, bool valid)
    {
        var author = CreateEntity(
            new() { ["Id"] = new(type, IsKey: true) },
            new() { ["Books"] = new("Book", NinjadogEntityRelationshipType.OneToMany) });
        var book = CreateEntity(new() { ["Id"] = new("int", IsKey: true), ["AuthorId"] = new(type) });
        var settings = CreateSettings(new()
        {
            ["Author"] = author with { SeedData = [new() { ["Id"] = key }] },
            ["Book"] = book with { SeedData = [new() { ["Id"] = 1 }, new() { ["Id"] = 2, ["AuthorId"] = reference }] },
        });

        var result = SemanticValidator.Validate(settings);

        Assert.Equal(valid, result.IsValid);
        Assert.Equal(valid ? [] : ["$.entities.Book.seedData[1].AuthorId"], result.Errors.Select(d => d.Path));
    }

    [Theory]
    [InlineData(1, 2, true)]
    [InlineData(2, 1, false)]
    public void NINJ004_SeedRowBeforeItsParentInTheSameEntity_IsAnError(int first, int second, bool valid)
    {
        var node = CreateEntity(
            new() { ["Id"] = new("int", IsKey: true), ["NodeId"] = new("int") },
            new() { ["Nodes"] = new("Node", NinjadogEntityRelationshipType.OneToMany) });
        var rows = new[] { first, second }.Select(id => id == 1
            ? new Dictionary<string, object> { ["Id"] = 1 }
            : new Dictionary<string, object> { ["Id"] = 2, ["NodeId"] = 1 });

        Assert.Equal(valid, SemanticValidator.Validate(CreateSettings(new() { ["Node"] = node with { SeedData = [.. rows] } })).IsValid);
    }

    [Theory]
    [InlineData("owner", "users", "NINJ018")]
    [InlineData("admin", "owner", "NINJ018")]
    [InlineData("public", "admin", null)]
    [InlineData("users", "owner", null)]
    public void NINJ018_WriteWiderThanRead_IsAnError(string read, string write, string? code)
    {
        var item = CreateEntity(new() { ["Id"] = new("int", IsKey: true) }) with { Access = new(read, write) };

        Assert.Equal(code, SemanticValidator.Validate(CreateSettings(new() { ["Item"] = item })).Errors.SingleOrDefault()?.Code);
    }

    [Theory]
    [InlineData("Password", false)]
    [InlineData("userPasswordHash", false)]
    [InlineData("PasswordHint", true)]
    public void NINJ019_PasswordProperty_IsAnError(string name, bool valid)
    {
        var account = CreateEntity(new() { ["Id"] = new("int", IsKey: true), [name] = new("string") });

        Assert.Equal(valid ? [] : ["NINJ019"], SemanticValidator.Validate(CreateSettings(new() { ["Account"] = account })).Errors.Select(d => d.Code));
    }

    [Fact]
    public void NINJ020_SeedRowsThatOnlyAnAdminSees_IsAWarning()
    {
        var item = CreateEntity(new() { ["Id"] = new("int", IsKey: true) }, seedData: [new() { ["Id"] = 1 }]);

        Assert.Contains(SemanticValidator.Validate(CreateSettings(new() { ["Item"] = item })).Warnings, d => d.Code == "NINJ020");
        Assert.Empty(SemanticValidator.Validate(CreateSettings(new() { ["Item"] = item with { Access = new("users", "admin") } })).Warnings);
    }

    private static NinjadogLoadedSettings CreateSettings(
        Dictionary<string, NinjadogEntity>? entities = null,
        Dictionary<string, List<string>>? enums = null)
    {
        var config = new NinjadogLoadedConfiguration(
            Name: "TestApp",
            Version: "1.0.0",
            Description: "Test",
            RootNamespace: "Test.App",
            OutputPath: ".");

        var loadedEntities = new NinjadogLoadedEntities();
        if (entities is not null)
        {
            foreach (var (key, value) in entities)
            {
                loadedEntities.Add(key, value);
            }
        }

        return new NinjadogLoadedSettings(config, loadedEntities, enums);
    }

    private static NinjadogEntity CreateEntity(
        NinjadogEntityProperties? properties = null,
        NinjadogEntityRelationships? relationships = null,
        List<Dictionary<string, object>>? seedData = null)
    {
        return new NinjadogEntity(properties ?? [], relationships, seedData);
    }
}
