namespace Ninjadog.Templates.CrudWebAPI.Template;

/// <summary>
/// Facts about an entity that several templates must agree on.
/// </summary>
internal static class EntityCode
{
    /// <summary>
    /// Who can use the endpoints of the entity. Without accounts, everything is public.
    /// </summary>
    internal static NinjadogEntityAccess GetAccess(this NinjadogEntity entity, bool hasAuth)
    {
        return hasAuth
            ? entity.Access ?? new NinjadogEntityAccess()
            : new NinjadogEntityAccess(NinjadogEntityAccess.Public, NinjadogEntityAccess.Public);
    }

    /// <summary>
    /// A property that is neither the key nor required may be absent: null in C#, in JSON and in the database.
    /// </summary>
    internal static bool IsNullable(this NinjadogEntityPropertyWithKey property)
    {
        return property is { IsKey: false, Required: false };
    }

    /// <summary>
    /// Integer keys are assigned by the database.
    /// </summary>
    internal static bool HasDatabaseKey(this NinjadogEntityWithKey entity)
    {
        return CSharp.TypeName(entity.Properties.GetEntityKey().Type) is "int" or "long";
    }

    /// <summary>
    /// Integer and Guid keys are assigned by the server; any other key comes from the client.
    /// </summary>
    internal static bool HasClientKey(this NinjadogEntityWithKey entity)
    {
        return !entity.HasDatabaseKey() && CSharp.TypeName(entity.Properties.GetEntityKey().Type) != "Guid";
    }

    /// <summary>
    /// Gets the route parameter of the key, which FastEndpoints binds by name to the key of the request.
    /// </summary>
    internal static string GetKeyRouteName(this NinjadogEntityWithKey entity)
    {
        var key = entity.Properties.GetEntityKey().PascalKey;
        return char.ToLowerInvariant(key[0]) + key[1..];
    }

    /// <summary>
    /// Gets a route parameter, constrained when ASP.NET Core has a constraint for the type.
    /// </summary>
    internal static string GetRouteParameter(string name, string type)
    {
        return CSharp.TypeName(type) switch
        {
            "Guid" => $"{{{name}:guid}}",
            "int" => $"{{{name}:int}}",
            "long" => $"{{{name}:long}}",
            _ => $"{{{name}}}"
        };
    }

    /// <summary>
    /// Gets the URL of an endpoint as clients see it, with the version that FastEndpoints adds.
    /// </summary>
    internal static string GetUrl(string route, NinjadogVersioningConfiguration? versioning)
    {
        return versioning is { IsUrlPath: true }
            ? $"/{versioning.Prefix}{versioning.DefaultVersion}{route}"
            : route;
    }

    /// <summary>
    /// Generates an alias that makes the domain class win over a type with the same name, such as Task or File.
    /// </summary>
    internal static string GenerateDomainAlias(this NinjadogEntityWithKey entity)
    {
        return $"using {entity.StringTokens.Model} = Domain.{entity.StringTokens.Model};";
    }

    /// <summary>
    /// Gets the parents of an entity with the child property that references each of them.
    /// </summary>
    internal static List<(NinjadogEntityWithKey Parent, NinjadogEntityPropertyWithKey ForeignKey)> GetParents(
        this NinjadogEntityWithKey child, List<NinjadogEntityWithKey> entities)
    {
        return
        [
            .. from parent in entities
               where parent.Relationships?.Values.Any(r => r.RelatedEntity == child.Key && r.HasForeignKey()) == true
               let foreignKey = GetForeignKey(parent, child)
               where foreignKey is not null
               select (parent, foreignKey)
        ];
    }

    /// <summary>
    /// Gets the child property that references the parent.
    /// </summary>
    internal static NinjadogEntityPropertyWithKey? GetForeignKey(NinjadogEntityWithKey parent, NinjadogEntityWithKey child)
    {
        var name = ForeignKeys.Find(parent.Key, parent, child);
        return child.Properties.FromKeys().FirstOrDefault(p => p.Key == name);
    }

    /// <summary>
    /// Orders entities so that parents come before their children. Entities in a cycle keep their order.
    /// </summary>
    internal static List<NinjadogEntityWithKey> ParentsFirst(this List<NinjadogEntityWithKey> entities)
    {
        var ordered = new List<NinjadogEntityWithKey>();
        var visited = new HashSet<string>();

        void Visit(NinjadogEntityWithKey entity)
        {
            if (!visited.Add(entity.Key))
            {
                return;
            }

            foreach (var (parent, _) in entity.GetParents(entities))
            {
                Visit(parent);
            }

            ordered.Add(entity);
        }

        entities.ForEach(Visit);
        return ordered;
    }

    /// <summary>
    /// Generates the properties of the domain entity and of the DTO.
    /// </summary>
    internal static string GenerateModelProperties(NinjadogEntityWithKey entity)
    {
        return Join(entity.Properties.FromKeys().Select(p =>
            GenerateProperty(p, setter: p.IsKey && entity.HasDatabaseKey() ? "set" : "init")));
    }

    /// <summary>
    /// Generates the properties of a response.
    /// </summary>
    internal static string GenerateResponseProperties(NinjadogEntityWithKey entity)
    {
        return Join(entity.Properties.FromKeys().Select(p => GenerateProperty(p)));
    }

    /// <summary>
    /// Generates the properties of a request. A required value type uses the C# "required" keyword:
    /// a missing value is a 400, while 0 and false remain valid values.
    /// </summary>
    internal static string GenerateRequestProperties(NinjadogEntityWithKey entity, bool includeKey, string? keyAttribute = null)
    {
        return Join(entity.Properties.FromKeys()
            .Where(p => includeKey || !p.IsKey)
            .Select(p => (p.IsKey && keyAttribute is not null ? $"    {keyAttribute}\n" : string.Empty)
                + GenerateProperty(p, p is { IsKey: false, Required: true } && !CSharp.IsReferenceType(p.Type) ? "required " : string.Empty)));
    }

    private static string GenerateProperty(NinjadogEntityPropertyWithKey p, string modifier = "", string setter = "init")
    {
        var nullable = p.IsNullable() ? "?" : string.Empty;
        var initializer = !p.IsNullable() && CSharp.IsReferenceType(p.Type) ? " = default!;" : string.Empty;

        return $"    public {modifier}{CSharp.TypeName(p.Type)}{nullable} {p.PascalKey} {{ get; {setter}; }}{initializer}";
    }

    private static string Join(IEnumerable<string> properties)
    {
        return string.Join("\n\n", properties);
    }
}
