using System.Text.RegularExpressions;
using Ninjadog.Helpers;

namespace Ninjadog.Settings.Validation;

/// <summary>
/// Validates parsed <see cref="NinjadogSettings"/> for semantic correctness.
/// Implements checks NINJ001 through NINJ015.
/// </summary>
public static partial class SemanticValidator
{
    private static readonly HashSet<string> _builtInTypes =
    [
        "string",
        "int", "Int32",
        "long", "Int64",
        "float", "Single",
        "double",
        "decimal",
        "bool", "Boolean",
        "Guid",
        "DateTime", "DateTimeOffset",
        "DateOnly", "TimeOnly",
        "byte[]",
        "String", "Decimal", "Double"
    ];

    private static readonly HashSet<string> _numericTypes =
    [
        "int", "Int32", "long", "Int64", "float", "Single", "double", "Double", "decimal", "Decimal"
    ];

    /// <summary>
    /// Names an entity or enum cannot have, because the generated code uses them unqualified: the non-generic types of the
    /// namespaces imported by ImplicitUsings (two words at most), generated namespaces and local variables.
    /// </summary>
    private static readonly HashSet<string> _reservedTypeNames =
    [
        "Action", "Activator", "ActivatorUtilities", "ApartmentState", "AppContext", "AppDomain", "ApplicationId",
        "ArgIterator", "Array", "AsyncCallback", "AsyncEnumerable", "Attribute", "AttributeTargets",
        "BackgroundService", "Barrier", "BinaryReader", "BinaryWriter", "BindingAddress", "BitConverter", "Boolean",
        "Buffer", "BufferedStream", "Byte", "CancellationToken", "Char", "CharEnumerator", "CompressedStack",
        "ConfigurationBinder", "ConfigurationManager", "ConfigurationPath", "ConfigurationProvider",
        "ConfigurationRoot", "ConfigurationSection", "Connection", "ConnectionInfo", "Console", "ConsoleColor",
        "ConsoleKey", "ConsoleModifiers", "ContextCallback", "Contracts", "Convert", "CountdownEvent", "Ct", "Database",
        "DateOnly", "DateTime", "Decimal", "Delegate", "DelegateStartup", "Directory", "DirectoryInfo", "Domain",
        "Double", "DriveInfo", "DriveType", "Endpoint", "Endpoints", "Enum", "Enumerable", "EnumerableExecutor",
        "EnumerableQuery", "Environment", "EnvironmentName", "Environments", "Error", "EventArgs", "EventId",
        "Exception", "ExecutionContext", "File", "FileAccess", "FileAttributes", "FileInfo", "FileMode", "FileShare",
        "FileStream", "Filter", "FormCollection", "FormFile", "FormattableString", "FragmentString", "GC", "Guid",
        "Half", "HandleInheritability", "HashCode", "HeaderDictionary", "Host", "HostDefaults", "HostString", "Http",
        "HttpClient", "HttpContent", "HttpContext", "HttpMethod", "HttpMethods", "HttpProtocol", "HttpRequest",
        "HttpResponse", "Index", "Int128", "Int16", "Int32", "Int64", "IntPtr", "Interlocked", "KeyedService",
        "LazyInitializer", "LinkGenerator", "LinkParser", "LoaderOptimization", "Lock", "LockCookie", "LogLevel",
        "LoggerFactory", "LoggerMessage", "Mapping", "MatchCasing", "MatchType", "MatcherPolicy", "Math", "MathF",
        "MemoryStream", "Message", "Microsoft", "Middleware", "MiddlewareFactory", "MidpointRounding", "ModuleHandle",
        "Monitor", "MulticastDelegate", "MultipartContent", "Mutex", "MutexAcl", "NativeOverlapped", "NotifyFilters",
        "Nullable", "Object", "ObjectFactory", "OperatingSystem", "Overlapped", "Parallel", "ParallelEnumerable",
        "ParallelQuery", "Path", "PathString", "PeriodicTimer", "Program", "QueryCollection", "QueryString",
        "Queryable", "Random", "RandomAccess", "Range", "Repositories", "Req", "RequestDelegate", "Result", "Results",
        "Route", "RouteBase", "RouteCollection", "RouteContext", "RouteData", "RouteDirection", "RouteEndpoint",
        "RouterMiddleware", "RoutingFeature", "SByte", "SearchOption", "SeekOrigin", "Semaphore", "SemaphoreAcl",
        "SemaphoreSlim", "SequencePosition", "ServiceCollection", "ServiceDescriptor", "ServiceLifetime",
        "ServiceProvider", "Services", "Single", "SpinLock", "SpinWait", "StartupBase", "StatusCodes", "Stream",
        "StreamContent", "StreamReader", "StreamWriter", "String", "StringComparer", "StringComparison",
        "StringContent", "StringReader", "StringWriter", "Summaries", "SynchronizationContext", "System", "Task",
        "TaskFactory", "TaskScheduler", "TaskStatus", "TextReader", "TextWriter", "Thread", "ThreadPool",
        "ThreadPriority", "ThreadStart", "ThreadState", "TimeOnly", "TimeProvider", "TimeSpan", "TimeZone", "Timeout",
        "Timer", "TimerCallback", "Tuple", "Type", "TypeCode", "TypedReference", "TypedResults", "UInt128", "UInt16",
        "UInt32", "UInt64", "Uri", "UriComponents", "UriFormat", "UriKind", "UriParser", "UriPartial", "Validation",
        "ValueTask", "ValueTuple", "ValueType", "Version", "Void", "Volatile", "WaitCallback", "WaitHandle",
        "WeakReference", "WebApplication"
    ];

    /// <summary>
    /// Validates the given settings for semantic correctness.
    /// </summary>
    /// <param name="settings">The parsed Ninjadog settings to validate.</param>
    /// <returns>A <see cref="SchemaValidationResult"/> containing any semantic issues.</returns>
    public static SchemaValidationResult Validate(NinjadogSettings settings)
    {
        var diagnostics = new List<ValidationDiagnostic>();

        CheckNinj011Identifiers(diagnostics, settings);
        CheckNinj012ConfigStrings(diagnostics, settings.Config);

        foreach (var (entityName, entity) in settings.Entities)
        {
            CheckNinj001KeyProperty(diagnostics, entityName, entity);
            CheckNinj002RelatedEntity(diagnostics, entityName, entity, settings);
            CheckNinj003SeedDataFieldNames(diagnostics, entityName, entity);
            CheckNinj004SeedDataTypes(diagnostics, entityName, entity);
            CheckNinj005NonBuiltInType(diagnostics, entityName, entity, settings);
            CheckNinj006MinMaxLength(diagnostics, entityName, entity);
            CheckNinj007MinMax(diagnostics, entityName, entity);
            CheckNinj008PascalCase(diagnostics, entityName);
            CheckNinj010SeedDataKeyUniqueness(diagnostics, entityName, entity);
            CheckNinj013MemberCollisions(diagnostics, entityName, entity, settings.Config);
            CheckNinj014Constraints(diagnostics, entityName, entity);
            CheckNinj015ReservedTypeName(diagnostics, entityName, $"$.entities.{entityName}", settings.Config);
        }

        foreach (var enumName in settings.Enums?.Keys.ToList() ?? [])
        {
            CheckNinj015ReservedTypeName(diagnostics, enumName, $"$.enums.{enumName}", settings.Config);
        }

        CheckNinj009EnumUniqueness(diagnostics, settings);

        var hasErrors = diagnostics.Any(d => d.Severity == ValidationSeverity.Error);
        return new SchemaValidationResult(!hasErrors, diagnostics);
    }

    private static void CheckNinj001KeyProperty(
        List<ValidationDiagnostic> diagnostics,
        string entityName,
        Entities.NinjadogEntity entity)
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
    }

    private static void CheckNinj002RelatedEntity(
        List<ValidationDiagnostic> diagnostics,
        string entityName,
        Entities.NinjadogEntity entity,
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
        Entities.NinjadogEntity entity)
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

    private static void CheckNinj004SeedDataTypes(
        List<ValidationDiagnostic> diagnostics,
        string entityName,
        Entities.NinjadogEntity entity)
    {
        if (entity.SeedData is null)
        {
            return;
        }

        for (var i = 0; i < entity.SeedData.Count; i++)
        {
            var row = entity.SeedData[i];
            foreach (var (fieldName, value) in row)
            {
                if (!entity.Properties.TryGetValue(fieldName, out var prop))
                {
                    continue;
                }

                if (!IsValueCompatibleWithType(value, prop.Type))
                {
                    diagnostics.Add(new ValidationDiagnostic(
                        "NINJ004",
                        $"Seed data value for '{fieldName}' in entity '{entityName}' at index {i} may not match type '{prop.Type}'.",
                        ValidationSeverity.Warning,
                        $"$.entities.{entityName}.seedData[{i}].{fieldName}"));
                }
            }
        }
    }

    private static void CheckNinj005NonBuiltInType(
        List<ValidationDiagnostic> diagnostics,
        string entityName,
        Entities.NinjadogEntity entity,
        NinjadogSettings settings)
    {
        foreach (var (propName, prop) in entity.Properties)
        {
            var type = prop.Type.StartsWith("List<", StringComparison.Ordinal) && prop.Type.EndsWith('>')
                ? prop.Type[5..^1]
                : prop.Type;

            if (_builtInTypes.Contains(type))
            {
                continue;
            }

            var hasEnum = settings.Enums is not null && settings.Enums.ContainsKey(type);
            var hasEntity = settings.Entities.ContainsKey(type);

            if (!hasEnum && !hasEntity)
            {
                diagnostics.Add(new ValidationDiagnostic(
                    "NINJ005",
                    $"Property '{propName}' in entity '{entityName}' uses type '{prop.Type}' which is not a built-in type and is not defined in the enums section.",
                    ValidationSeverity.Error,
                    $"$.entities.{entityName}.properties.{propName}.type"));
            }
        }
    }

    private static void CheckNinj006MinMaxLength(
        List<ValidationDiagnostic> diagnostics,
        string entityName,
        Entities.NinjadogEntity entity)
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
        Entities.NinjadogEntity entity)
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

    private static void CheckNinj008PascalCase(
        List<ValidationDiagnostic> diagnostics,
        string entityName)
    {
        if (!PascalCaseRegex().IsMatch(entityName))
        {
            diagnostics.Add(new ValidationDiagnostic(
                "NINJ008",
                $"Entity name '{entityName}' should be PascalCase.",
                ValidationSeverity.Warning,
                $"$.entities.{entityName}"));
        }
    }

    private static void CheckNinj009EnumUniqueness(
        List<ValidationDiagnostic> diagnostics,
        NinjadogSettings settings)
    {
        if (settings.Enums is null)
        {
            return;
        }

        foreach (var (enumName, values) in settings.Enums)
        {
            var seen = new HashSet<string>();
            foreach (var value in values)
            {
                if (!seen.Add(value))
                {
                    diagnostics.Add(new ValidationDiagnostic(
                        "NINJ009",
                        $"Enum '{enumName}' contains duplicate value '{value}'.",
                        ValidationSeverity.Warning,
                        $"$.enums.{enumName}"));
                }
            }
        }
    }

    private static void CheckNinj010SeedDataKeyUniqueness(
        List<ValidationDiagnostic> diagnostics,
        string entityName,
        Entities.NinjadogEntity entity)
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
        CheckNamespace("name", settings.Config.Name);
        CheckNamespace("rootNamespace", settings.Config.RootNamespace);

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

        void CheckNamespace(string field, string value)
        {
            foreach (var segment in value.Split('.'))
            {
                Check($"Config '{field}' '{value}': segment", segment, $"$.config.{field}");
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
    /// Rejects characters that would end the C#, JSON or YAML string these values are written into, and that have
    /// no use there. Free text (description, patterns, seed data) may hold quotes: the templates must escape it.
    /// </summary>
    private static void CheckNinj012ConfigStrings(List<ValidationDiagnostic> diagnostics, Config.NinjadogConfiguration config)
    {
        Check("version", [config.Version]);
        Check("cors.origins", config.Cors?.Origins);
        Check("cors.methods", config.Cors?.Methods);
        Check("cors.headers", config.Cors?.Headers);
        Check("auth.issuer", [config.Auth?.Issuer]);
        Check("auth.audience", [config.Auth?.Audience]);
        Check("auth.roles", config.Auth?.Roles);
        Check("versioning.prefix", [config.Versioning?.Prefix]);
        Check("versioning.headerName", [config.Versioning?.HeaderName]);

        if (config.Description.Any(char.IsControl))
        {
            Add("description", "must be a single line, without control characters");
        }

        void Check(string field, IEnumerable<string?>? values)
        {
            if (values?.Any(value => value?.Any(c => c is '"' or '\\' || char.IsControl(c)) == true) == true)
            {
                Add(field, "must not contain quotes, backslashes or control characters");
            }
        }

        void Add(string field, string problem)
            => diagnostics.Add(new ValidationDiagnostic(
                "NINJ012",
                $"Config '{field}' {problem}.",
                ValidationSeverity.Error,
                $"$.config.{field}"));
    }

    private static void CheckNinj013MemberCollisions(
        List<ValidationDiagnostic> diagnostics,
        string entityName,
        Entities.NinjadogEntity entity,
        Config.NinjadogConfiguration config)
    {
        // The generated class has these members already. A member cannot have the name of its class either.
        HashSet<string> taken = [entityName];
        if (config.SoftDelete)
        {
            taken.UnionWith(["IsDeleted", "DeletedAt"]);
        }

        if (config.Auditing)
        {
            taken.UnionWith(["CreatedAt", "UpdatedAt"]);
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

    private static void CheckNinj015ReservedTypeName(
        List<ValidationDiagnostic> diagnostics,
        string name,
        string path,
        Config.NinjadogConfiguration config)
    {
        if (_reservedTypeNames.Contains(name)
            || config.RootNamespace.Split('.').Contains(name)
            || (config.Auth is not null && name is "Auth" or "Token" or "User"))
        {
            diagnostics.Add(new ValidationDiagnostic(
                "NINJ015",
                $"The name '{name}' clashes with a .NET type or a name used by the generated code. Use a more specific one, such as '{name}Item'.",
                ValidationSeverity.Error,
                path));
        }
    }

    private static void CheckNinj014Constraints(
        List<ValidationDiagnostic> diagnostics,
        string entityName,
        Entities.NinjadogEntity entity)
    {
        foreach (var (propertyName, property) in entity.Properties)
        {
            var isText = property.Type is "string" or "String";
            var problem = (property.MinLength ?? property.MaxLength) is not null && !isText
                ? "minLength and maxLength only apply to strings"
                : property.Pattern is not null && !isText
                    ? "pattern only applies to strings"
                    : (property.Min ?? property.Max) is not null && !_numericTypes.Contains(property.Type)
                        ? "min and max only apply to numbers"
                        : property.Pattern is not null && !IsValidPattern(property.Pattern)
                            ? $"pattern '{property.Pattern}' is not a valid regular expression"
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

    private static bool IsValueCompatibleWithType(object value, string type)
    {
        return type.ToLowerInvariant() switch
        {
            "string" => value is string,
            "int" or "int32" => value is int or long,
            "long" or "int64" => value is int or long,
            "float" or "single" => value is int or long or float or double or decimal,
            "double" => value is int or long or float or double or decimal,
            "decimal" => value is int or long or float or double or decimal,
            "bool" or "boolean" => value is bool,
            "guid" => value is string s && Guid.TryParse(s, out _),
            _ => true // Unknown types pass (enum values are strings)
        };
    }

    [GeneratedRegex(@"\A[A-Za-z_][A-Za-z0-9_]*\z")]
    private static partial Regex IdentifierRegex();

    [GeneratedRegex(@"^[A-Z][a-zA-Z0-9]*$")]
    private static partial Regex PascalCaseRegex();
}
