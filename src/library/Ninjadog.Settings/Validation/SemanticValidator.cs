using System.Text.RegularExpressions;
using Ninjadog.Helpers;
using Ninjadog.Settings.Entities;

namespace Ninjadog.Settings.Validation;

/// <summary>
/// Validates parsed <see cref="NinjadogSettings"/> for semantic correctness.
/// Implements the checks NINJ001 to NINJ020. The JSON schema already refuses what 008 and 009 were for.
/// </summary>
public static partial class SemanticValidator
{
    /// <summary>
    /// Names an entity or enum cannot have, because the generated code would confuse them, or the names derived from them
    /// such as HttpResponse and IHostedService, with types it uses unqualified. The names of built-in types are reserved too.
    /// Found by compiling an application with entities named like every type of the implicit usings.
    /// </summary>
    private static readonly HashSet<string> _reservedTypeNames =
    [
        "Background", "Domain", "Empty", "Error", "Hosted", "Http", "InternalError", "Keyed", "Web"
    ];

    /// <summary>
    /// Segments a root namespace cannot have, because they would hide a type or namespace that the generated code uses.
    /// Found by compiling the same application with a namespace per name.
    /// </summary>
    private static readonly HashSet<string> _reservedNamespaceSegments =
    [
        "Assert", "CancellationToken", "ConfigurationManager", "Convert", "CultureInfo", "DatabaseInitializer",
        "DatabaseSeeder", "DateOnly", "DateTime", "DateTimeOffset", "DateTimeStyles", "DbType", "DynamicParameters",
        "Enum", "Enumerable", "Environment", "Exception", "FastEndpoints", "GC", "Guid", "HttpClient",
        "HttpContext", "Math", "Microsoft", "Program", "RequestDelegate", "SqlMapper", "StatusCodes",
        "StringComparer", "StringComparison", "System", "Task", "TimeOnly", "TimeSpan", "Uri", "WebApplication"
    ];

    private static readonly string[] _keyTypes = ["Guid", "int", "long", "string"];

    /// <summary>
    /// Validates the given settings for semantic correctness.
    /// </summary>
    /// <param name="settings">The parsed Ninjadog settings to validate.</param>
    /// <returns>A <see cref="SchemaValidationResult"/> containing any semantic issues.</returns>
    public static SchemaValidationResult Validate(NinjadogSettings settings)
    {
        var diagnostics = new List<ValidationDiagnostic>();

        CheckNinj011Identifiers(diagnostics, settings);

        foreach (var (entityName, entity) in settings.Entities)
        {
            CheckNinj001KeyProperty(diagnostics, entityName, entity);
            CheckNinj002RelatedEntity(diagnostics, entityName, entity, settings);
            CheckNinj003SeedDataFieldNames(diagnostics, entityName, entity);
            CheckNinj004SeedDataValues(diagnostics, entityName, entity, settings);
            CheckNinj005NonBuiltInType(diagnostics, entityName, entity, settings);
            CheckNinj006MinMaxLength(diagnostics, entityName, entity);
            CheckNinj007MinMax(diagnostics, entityName, entity);
            CheckNinj010SeedDataKeyUniqueness(diagnostics, entityName, entity);
            CheckNinj013MemberCollisions(diagnostics, entityName, entity, settings.Config);
            CheckNinj014Constraints(diagnostics, entityName, entity);
            CheckNinj018Access(diagnostics, entityName, entity);
            CheckNinj019Password(diagnostics, entityName, entity);
            CheckNinj015ReservedTypeName(diagnostics, entityName, $"$.entities.{entityName}", settings);
        }

        foreach (var enumName in settings.Enums?.Keys.ToList() ?? [])
        {
            CheckNinj015ReservedTypeName(diagnostics, enumName, $"$.enums.{enumName}", settings);
        }

        CheckNinj012SameName(diagnostics, settings);

        // The rules below read the key of the entities.
        if (diagnostics.All(d => d.Code is not ("NINJ001" or "NINJ002")))
        {
            CheckNinj016ForeignKeys(diagnostics, settings);
            CheckNinj017RelationshipCycles(diagnostics, settings);

            if (diagnostics.All(d => d.Code is not "NINJ004"))
            {
                CheckNinj004SeedDataForeignKeys(diagnostics, settings);
            }
        }

        var hasErrors = diagnostics.Any(d => d.Severity == ValidationSeverity.Error);
        return new SchemaValidationResult(!hasErrors, diagnostics);
    }

    private static void CheckNinj001KeyProperty(
        List<ValidationDiagnostic> diagnostics,
        string entityName,
        NinjadogEntity entity)
    {
        var keyCount = entity.Properties.Count(p => p.Value.IsKey);

        if (keyCount != 1)
        {
            diagnostics.Add(new ValidationDiagnostic(
                "NINJ001",
                $"Entity '{entityName}' must have exactly one isKey property, but found {keyCount}.",
                ValidationSeverity.Error,
                $"$.entities.{entityName}.properties"));
        }

        foreach (var (name, key) in entity.Properties.Where(p => p.Value.IsKey && BuiltInTypes.Find(p.Value.Type) is { } type && !_keyTypes.Contains(type)))
        {
            diagnostics.Add(new ValidationDiagnostic(
                "NINJ001",
                $"Key '{name}' in entity '{entityName}' has the type '{key.Type}'. The type of a key must be {string.Join(", ", _keyTypes)}.",
                ValidationSeverity.Error,
                $"$.entities.{entityName}.properties.{name}.type"));
        }
    }

    private static void CheckNinj002RelatedEntity(
        List<ValidationDiagnostic> diagnostics,
        string entityName,
        NinjadogEntity entity,
        NinjadogSettings settings)
    {
        if (entity.Relationships is null)
        {
            return;
        }

        foreach (var (relName, rel) in entity.Relationships)
        {
            if (!settings.Entities.ContainsKey(rel.RelatedEntity))
            {
                diagnostics.Add(new ValidationDiagnostic(
                    "NINJ002",
                    $"Relationship '{relName}' in entity '{entityName}' references non-existent entity '{rel.RelatedEntity}'.",
                    ValidationSeverity.Error,
                    $"$.entities.{entityName}.relationships.{relName}.relatedEntity"));
            }
        }
    }

    private static void CheckNinj003SeedDataFieldNames(
        List<ValidationDiagnostic> diagnostics,
        string entityName,
        NinjadogEntity entity)
    {
        if (entity.SeedData is null)
        {
            return;
        }

        var propertyNames = new HashSet<string>(entity.Properties.Keys);

        for (var i = 0; i < entity.SeedData.Count; i++)
        {
            var row = entity.SeedData[i];
            foreach (var fieldName in row.Keys)
            {
                if (!propertyNames.Contains(fieldName))
                {
                    diagnostics.Add(new ValidationDiagnostic(
                        "NINJ003",
                        $"Seed data field '{fieldName}' in entity '{entityName}' at index {i} does not match any property.",
                        ValidationSeverity.Error,
                        $"$.entities.{entityName}.seedData[{i}].{fieldName}"));
                }
            }
        }
    }

    private static void CheckNinj004SeedDataValues(
        List<ValidationDiagnostic> diagnostics,
        string entityName,
        NinjadogEntity entity,
        NinjadogSettings settings)
    {
        for (var i = 0; i < entity.SeedData?.Count; i++)
        {
            var row = entity.SeedData[i];

            foreach (var (name, property) in entity.Properties)
            {
                var enumValues = settings.Enums?.GetValueOrDefault(property.Type);
                var problem = !row.TryGetValue(name, out var value)
                    ? property.IsKey || property.Required ? $"has no value for '{name}', which is {(property.IsKey ? "the key" : "required")}" : null
                    : SeedValues.IsValid(value, property.Type, enumValues)
                        ? null
                        : $"has the value '{value}' for '{name}', which is not a valid {property.Type}"
                            + (enumValues is null ? string.Empty : $". Use one of: {string.Join(", ", enumValues)}");

                if (problem is not null)
                {
                    diagnostics.Add(new ValidationDiagnostic(
                        "NINJ004",
                        $"Seed data in entity '{entityName}' at index {i} {problem}.",
                        ValidationSeverity.Error,
                        $"$.entities.{entityName}.seedData[{i}].{name}"));
                }
            }
        }
    }

    /// <summary>
    /// The database refuses a seed row whose parent is missing, and then the generated app does not start.
    /// </summary>
    private static void CheckNinj004SeedDataForeignKeys(List<ValidationDiagnostic> diagnostics, NinjadogSettings settings)
    {
        foreach (var (parentName, parent) in settings.Entities)
        {
            var key = parent.Properties.First(p => p.Value.IsKey);
            var childNames = (parent.Relationships ?? []).Values.Where(r => r.HasForeignKey()).Select(r => r.RelatedEntity).Distinct();

            foreach (var childName in childNames)
            {
                var child = settings.Entities[childName];
                if (child.SeedData is null || ForeignKeys.Find(parentName, parent, child) is not { } foreignKey)
                {
                    continue;
                }

                // Rows are inserted in order, so a row of the same entity must come after its parent.
                var isSelf = childName == parentName;
                var problem = isSelf
                    ? "no earlier row has this key. Put the parent row first."
                    : $"no seed row of '{parentName}' has this key. Add that row, or change the value.";
                var keys = (isSelf ? [] : parent.SeedData ?? []).Select(row => SeedValues.Normalize(row[key.Key], key.Value.Type)).ToHashSet();

                for (var i = 0; i < child.SeedData.Count; i++)
                {
                    var row = child.SeedData[i];
                    if (isSelf)
                    {
                        keys.Add(SeedValues.Normalize(row[key.Key], key.Value.Type));
                    }

                    if (row.TryGetValue(foreignKey, out var value) && !keys.Contains(SeedValues.Normalize(value, child.Properties[foreignKey].Type)))
                    {
                        diagnostics.Add(new ValidationDiagnostic(
                            "NINJ004",
                            $"Seed data in entity '{childName}' at index {i} has the value '{value}' for '{foreignKey}', but {problem}",
                            ValidationSeverity.Error,
                            $"$.entities.{childName}.seedData[{i}].{foreignKey}"));
                    }
                }
            }
        }
    }

    private static void CheckNinj005NonBuiltInType(
        List<ValidationDiagnostic> diagnostics,
        string entityName,
        NinjadogEntity entity,
        NinjadogSettings settings)
    {
        foreach (var (propName, prop) in entity.Properties)
        {
            var problem = BuiltInTypes.Find(prop.Type) is not { } type
                ? settings.Enums?.ContainsKey(prop.Type) == true
                    ? null
                    : "is neither a built-in type (string, int, long, float, double, decimal, bool, Guid, DateTime, DateTimeOffset, "
                        + "DateOnly, TimeOnly, byte[]) nor defined in the enums section. Use a relationship to link entities; "
                        + "a property is optional unless it has \"required\": true"
                : type == "byte[]" && settings.Config.Aot
                    ? "is not supported by Dapper.AOT. Disable features.aot or use a string"
                    : null;

            if (problem is not null)
            {
                diagnostics.Add(new ValidationDiagnostic(
                    "NINJ005",
                    $"Property '{propName}' in entity '{entityName}' has the type '{prop.Type}', which {problem}.",
                    ValidationSeverity.Error,
                    $"$.entities.{entityName}.properties.{propName}.type"));
            }
        }
    }

    private static void CheckNinj006MinMaxLength(
        List<ValidationDiagnostic> diagnostics,
        string entityName,
        NinjadogEntity entity)
    {
        foreach (var (propName, prop) in entity.Properties)
        {
            if (prop.MinLength.HasValue && prop.MaxLength.HasValue && prop.MinLength > prop.MaxLength)
            {
                diagnostics.Add(new ValidationDiagnostic(
                    "NINJ006",
                    $"Property '{propName}' in entity '{entityName}' has minLength ({prop.MinLength}) greater than maxLength ({prop.MaxLength}).",
                    ValidationSeverity.Error,
                    $"$.entities.{entityName}.properties.{propName}"));
            }
        }
    }

    private static void CheckNinj007MinMax(
        List<ValidationDiagnostic> diagnostics,
        string entityName,
        NinjadogEntity entity)
    {
        foreach (var (propName, prop) in entity.Properties)
        {
            if (prop.Min.HasValue && prop.Max.HasValue && prop.Min > prop.Max)
            {
                diagnostics.Add(new ValidationDiagnostic(
                    "NINJ007",
                    $"Property '{propName}' in entity '{entityName}' has min ({prop.Min}) greater than max ({prop.Max}).",
                    ValidationSeverity.Error,
                    $"$.entities.{entityName}.properties.{propName}"));
            }
        }
    }

    private static void CheckNinj010SeedDataKeyUniqueness(
        List<ValidationDiagnostic> diagnostics,
        string entityName,
        NinjadogEntity entity)
    {
        if (entity.SeedData is null)
        {
            return;
        }

        var keyPropName = entity.Properties
            .FirstOrDefault(p => p.Value.IsKey).Key;

        if (keyPropName is null)
        {
            return;
        }

        var seenKeys = new HashSet<string>();
        for (var i = 0; i < entity.SeedData.Count; i++)
        {
            var row = entity.SeedData[i];
            if (row.TryGetValue(keyPropName, out var keyValue))
            {
                var keyStr = keyValue.ToString()!;
                if (!seenKeys.Add(keyStr))
                {
                    diagnostics.Add(new ValidationDiagnostic(
                        "NINJ010",
                        $"Seed data in entity '{entityName}' has duplicate key value '{keyStr}' at index {i}.",
                        ValidationSeverity.Warning,
                        $"$.entities.{entityName}.seedData[{i}].{keyPropName}"));
                }
            }
        }
    }

    /// <summary>
    /// Every name below ends up in C# code, and most of them in SQL and file paths too. The JSON schema
    /// constrains some of them, but its patterns accept a trailing newline, and settings can be built in code.
    /// </summary>
    private static void CheckNinj011Identifiers(List<ValidationDiagnostic> diagnostics, NinjadogSettings settings)
    {
        if (!ProjectNameRegex().IsMatch(settings.Config.Name))
        {
            diagnostics.Add(new ValidationDiagnostic(
                "NINJ011",
                $"Config 'name' '{settings.Config.Name}' is not a valid project name. Use letters, digits, '_', '-' and '.', and start and end with a letter or digit.",
                ValidationSeverity.Error,
                "$.config.name"));
        }

        foreach (var segment in settings.Config.RootNamespace.Split('.'))
        {
            Check($"Config 'rootNamespace' '{settings.Config.RootNamespace}': segment", segment, "$.config.rootNamespace");

            if (_reservedNamespaceSegments.Contains(segment))
            {
                diagnostics.Add(new ValidationDiagnostic(
                    "NINJ015",
                    $"The segment '{segment}' of config 'rootNamespace' would hide a .NET type or namespace that the generated code uses. Use another one, such as '{segment}App'.",
                    ValidationSeverity.Error,
                    "$.config.rootNamespace"));
            }
        }

        foreach (var (entityName, entity) in settings.Entities)
        {
            Check("Entity name", entityName, $"$.entities.{entityName}");

            foreach (var propertyName in entity.Properties.Keys)
            {
                Check("Property name", propertyName, $"$.entities.{entityName}.properties.{propertyName}");
            }

            foreach (var relationshipName in entity.Relationships?.Keys.ToList() ?? [])
            {
                Check("Relationship name", relationshipName, $"$.entities.{entityName}.relationships.{relationshipName}");
            }
        }

        foreach (var (enumName, values) in settings.Enums ?? [])
        {
            Check("Enum name", enumName, $"$.enums.{enumName}");

            foreach (var value in values)
            {
                Check($"Value of enum '{enumName}'", value, $"$.enums.{enumName}");
            }
        }

        void Check(string what, string name, string path)
        {
            if (!IdentifierRegex().IsMatch(name))
            {
                diagnostics.Add(new ValidationDiagnostic(
                    "NINJ011",
                    $"{what} '{name}' is not a valid C# identifier. Use letters, digits and underscores, and do not start with a digit.",
                    ValidationSeverity.Error,
                    path));
            }
            else if (CSharpKeywords.Contains(name))
            {
                diagnostics.Add(new ValidationDiagnostic(
                    "NINJ011",
                    $"{what} '{name}' is a reserved C# keyword. Use '{char.ToUpperInvariant(name[0])}{name[1..]}' or another name.",
                    ValidationSeverity.Error,
                    path));
            }
        }
    }

    /// <summary>
    /// Compared without regard to case, like file names on some systems, table names and routes.
    /// </summary>
    private static void CheckNinj012SameName(List<ValidationDiagnostic> diagnostics, NinjadogSettings settings)
    {
        var plurals = settings.Entities.Keys.GroupBy(name => new StringTokens(name).Models, StringComparer.OrdinalIgnoreCase);
        foreach (var names in plurals.Where(g => g.Count() > 1))
        {
            Add($"Entities {string.Join(" and ", names.Select(n => $"'{n}'"))} have the same plural '{names.Key}'", names.Last());
        }

        foreach (var name in settings.Entities.Keys.Where(e => settings.Enums?.Keys.Contains(e, StringComparer.OrdinalIgnoreCase) == true))
        {
            Add($"'{name}' is the name of an entity and of an enum", name);
        }

        void Add(string problem, string name)
            => diagnostics.Add(new ValidationDiagnostic(
                "NINJ012", $"{problem}. Rename one of them.", ValidationSeverity.Error, $"$.entities.{name}"));
    }

    private static void CheckNinj013MemberCollisions(
        List<ValidationDiagnostic> diagnostics,
        string entityName,
        NinjadogEntity entity,
        Config.NinjadogConfiguration config)
    {
        // The generated class has these members already. A member cannot have the name of its class either.
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { entityName };
        if (config.SoftDelete)
        {
            taken.UnionWith(["IsDeleted", "DeletedAt"]);
        }

        if (config.Auditing)
        {
            taken.UnionWith(["CreatedAt", "UpdatedAt"]);
        }

        if (config.Auth is not null && (entity.Access ?? new()).HasOwner)
        {
            taken.Add("CreatedBy");
        }

        foreach (var propertyName in entity.Properties.Keys.Where(name => name.Length > 0))
        {
            var memberName = char.ToUpperInvariant(propertyName[0]) + propertyName[1..];
            if (!taken.Add(memberName))
            {
                diagnostics.Add(new ValidationDiagnostic(
                    "NINJ013",
                    $"Property '{propertyName}' in entity '{entityName}' becomes the member '{memberName}', which is already taken by the entity itself, another property or an enabled feature.",
                    ValidationSeverity.Error,
                    $"$.entities.{entityName}.properties.{propertyName}"));
            }
        }
    }

    /// <summary>
    /// NINJ018: write access must not be wider than read access.
    /// NINJ020: seed rows have no owner.
    /// </summary>
    private static void CheckNinj018Access(List<ValidationDiagnostic> diagnostics, string entityName, NinjadogEntity entity)
    {
        var access = entity.Access ?? new();
        var levels = NinjadogEntityAccess.Levels.ToList();
        if (levels.IndexOf(access.Write) < levels.IndexOf(access.Read))
        {
            diagnostics.Add(new ValidationDiagnostic(
                "NINJ018",
                $"Entity '{entityName}' has write access '{access.Write}', which is wider than its read access '{access.Read}': some users could change rows that they cannot see.",
                ValidationSeverity.Error,
                $"$.entities.{entityName}.access.write"));
        }

        if (access.Read == NinjadogEntityAccess.Owner && entity.SeedData is { Count: > 0 })
        {
            diagnostics.Add(new ValidationDiagnostic(
                "NINJ020",
                $"The seed rows of entity '{entityName}' have no owner, so only an admin sees them. For data that all users share, set \"access\": {{ \"read\": \"users\", \"write\": \"admin\" }}.",
                ValidationSeverity.Warning,
                $"$.entities.{entityName}.access"));
        }
    }

    /// <summary>
    /// NINJ019: a password property would be stored in clear and sent back. The generated accounts hash theirs.
    /// </summary>
    private static void CheckNinj019Password(List<ValidationDiagnostic> diagnostics, string entityName, NinjadogEntity entity)
    {
        foreach (var name in entity.Properties.Keys.Where(name =>
            name.EndsWith("Password", StringComparison.OrdinalIgnoreCase) || name.EndsWith("PasswordHash", StringComparison.OrdinalIgnoreCase)))
        {
            diagnostics.Add(new ValidationDiagnostic(
                "NINJ019",
                $"Property '{name}' in entity '{entityName}' would be stored as it is, and sent back by the API. Remove it: the generated API has accounts already, with hashed passwords, at /api/auth/register and /api/auth/login. Keep in '{entityName}' only what belongs to the user, such as a name.",
                ValidationSeverity.Error,
                $"$.entities.{entityName}.properties.{name}"));
        }
    }

    private static void CheckNinj015ReservedTypeName(
        List<ValidationDiagnostic> diagnostics,
        string name,
        string path,
        NinjadogSettings settings)
    {
        // UserDto is fine, except next to an entity User.
        var owner = settings.Entities.Keys.FirstOrDefault(entity => entity.Length > 0 && GetGeneratedNames(new StringTokens(entity)).Contains(name));
        var problem = owner is not null
            ? $"is also the name of a class generated for entity '{owner}'"
            : _reservedTypeNames.Contains(name) || BuiltInTypes.Find(name) is not null
                ? "clashes with a .NET type or a name used by the generated code"
                : null;

        if (problem is not null)
        {
            diagnostics.Add(new ValidationDiagnostic(
                "NINJ015",
                $"The name '{name}' {problem}. Use a more specific one, such as '{name}Item'.",
                ValidationSeverity.Error,
                path));
        }
    }

    private static string[] GetGeneratedNames(StringTokens entity)
    {
        return
        [
            entity.ClassModelDto, entity.ClassModelResponse, entity.ClassGetAllModelsResponse,
            entity.ClassModelService, entity.InterfaceModelService, entity.ClassModelRepository, entity.InterfaceModelRepository,
            entity.ClassCreateModelRequest, entity.ClassUpdateModelRequest, entity.ClassGetModelRequest, entity.ClassDeleteModelRequest
        ];
    }

    private static void CheckNinj016ForeignKeys(List<ValidationDiagnostic> diagnostics, NinjadogSettings settings)
    {
        var parents = new Dictionary<(string Child, string ForeignKey), string>();

        foreach (var (parentName, parent) in settings.Entities)
        {
            foreach (var (relationshipName, relationship) in parent.Relationships ?? [])
            {
                var child = settings.Entities[relationship.RelatedEntity];
                var parentKey = parent.Properties.First(p => p.Value.IsKey).Value;
                var foreignKey = ForeignKeys.Find(parentName, parent, child);
                var path = $"$.entities.{parentName}.relationships.{relationshipName}";
                var what = $"Relationship '{relationshipName}' in entity '{parentName}'";

                if (!relationship.HasForeignKey())
                {
                    diagnostics.Add(new ValidationDiagnostic(
                        "NINJ016",
                        $"{what} has the type {relationship.RelationshipType}, for which nothing is generated. Use OneToMany or OneToOne; for a many-to-many relationship, add an entity that is the child of both sides.",
                        ValidationSeverity.Warning,
                        path));
                }
                else if (foreignKey is null)
                {
                    var name = ForeignKeys.GetName(parentName, parent);
                    var isKey = child.Properties.Any(p => p.Value.IsKey && p.Key.Equals(name, StringComparison.OrdinalIgnoreCase));
                    var advice = (isKey ? $"'{name}' is its own key: rename that key to 'Id', then add" : "Add")
                        + $" the property '{name}' of type '{parentKey.Type}' to it.";
                    diagnostics.Add(new ValidationDiagnostic(
                        "NINJ016",
                        $"{what} generates nothing, because '{relationship.RelatedEntity}' has no foreign key. {advice}",
                        ValidationSeverity.Warning,
                        path));
                }
                else if (BuiltInTypes.Find(child.Properties[foreignKey].Type) != BuiltInTypes.Find(parentKey.Type))
                {
                    diagnostics.Add(new ValidationDiagnostic(
                        "NINJ016",
                        $"Property '{foreignKey}' in entity '{relationship.RelatedEntity}' references the key of '{parentName}', so its type must be '{parentKey.Type}', not '{child.Properties[foreignKey].Type}'.",
                        ValidationSeverity.Error,
                        $"$.entities.{relationship.RelatedEntity}.properties.{foreignKey}.type"));
                }
                else if (!parents.TryAdd((relationship.RelatedEntity, foreignKey), parentName) && parents[(relationship.RelatedEntity, foreignKey)] is var other && other != parentName)
                {
                    diagnostics.Add(new ValidationDiagnostic(
                        "NINJ016",
                        $"Property '{foreignKey}' in entity '{relationship.RelatedEntity}' is the foreign key of both '{other}' and '{parentName}'. Rename the key of one of them, or remove a relationship.",
                        ValidationSeverity.Error,
                        path));
                }
            }
        }
    }

    /// <summary>
    /// SQLite creates tables that reference each other. The other databases cannot create the first one.
    /// </summary>
    private static void CheckNinj017RelationshipCycles(List<ValidationDiagnostic> diagnostics, NinjadogSettings settings)
    {
        if (settings.Config.DatabaseProvider == "sqlite")
        {
            return;
        }

        foreach (var name in settings.Entities.Keys)
        {
            var reached = new HashSet<string>();
            var pending = new Queue<string>(GetChildren(name));

            while (pending.TryDequeue(out var child))
            {
                if (reached.Add(child))
                {
                    GetChildren(child).ForEach(pending.Enqueue);
                }
            }

            if (reached.Contains(name))
            {
                diagnostics.Add(new ValidationDiagnostic(
                    "NINJ017",
                    $"Entity '{name}' is its own ancestor through the relationships of other entities, so its table cannot be created on {settings.Config.DatabaseProvider}. Remove one of the relationships or the foreign key.",
                    ValidationSeverity.Error,
                    $"$.entities.{name}.relationships"));
            }
        }

        // An entity can reference itself.
        List<string> GetChildren(string name)
        {
            var parent = settings.Entities[name];
            return
            [
                .. (parent.Relationships ?? []).Values
                    .Where(r => r.RelatedEntity != name && r.HasForeignKey()
                        && ForeignKeys.Find(name, parent, settings.Entities[r.RelatedEntity]) is not null)
                    .Select(r => r.RelatedEntity)
            ];
        }
    }

    private static void CheckNinj014Constraints(
        List<ValidationDiagnostic> diagnostics,
        string entityName,
        NinjadogEntity entity)
    {
        foreach (var (propertyName, property) in entity.Properties)
        {
            var type = BuiltInTypes.Find(property.Type);
            var hasLength = (property.MinLength ?? property.MaxLength) is not null;
            decimal[] limits = [.. new[] { property.Min, property.Max }.OfType<decimal>()];

            var problem = hasLength && type != "string" ? "minLength and maxLength only apply to strings"
                : property.Pattern is not null && type != "string" ? "pattern only applies to strings"
                : property.Pattern is not null && !IsValidPattern(property.Pattern) ? $"pattern '{property.Pattern}' is not a valid regular expression"
                : limits.Length > 0 && type is not ("int" or "long" or "float" or "double" or "decimal") ? "min and max only apply to numbers"
                : type is "int" or "long" && limits.Any(limit => !SeedValues.IsValid(limit, type, null)) ? $"min and max must be a valid {type}"
                : null;

            if (problem is not null)
            {
                diagnostics.Add(new ValidationDiagnostic(
                    "NINJ014",
                    $"Property '{propertyName}' in entity '{entityName}': {problem}.",
                    ValidationSeverity.Error,
                    $"$.entities.{entityName}.properties.{propertyName}"));
            }
        }
    }

    private static bool IsValidPattern(string pattern)
    {
        try
        {
            _ = new Regex(pattern, RegexOptions.None, TimeSpan.FromSeconds(1));
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    [GeneratedRegex(@"\A[A-Za-z_][A-Za-z0-9_]*\z")]
    private static partial Regex IdentifierRegex();

    [GeneratedRegex(@"\A[A-Za-z0-9]([A-Za-z0-9_.-]*[A-Za-z0-9])?\z")]
    private static partial Regex ProjectNameRegex();
}
