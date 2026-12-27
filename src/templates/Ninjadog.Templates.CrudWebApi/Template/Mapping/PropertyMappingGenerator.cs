namespace Ninjadog.Templates.CrudWebAPI.Template.Mapping;

/// <summary>
/// Generates the property assignments of the mapping code.
/// </summary>
internal static class PropertyMappingGenerator
{
    /// <summary>
    /// Copies every property from the source. The key is left out when the source has none.
    /// </summary>
    internal static string Generate(NinjadogEntityWithKey entity, string source, int indent, bool newKey = false)
    {
        var assignments = entity.Properties.FromKeys()
            .Where(p => !(newKey && p.IsKey && entity.HasDatabaseKey()))
            .Select(p => newKey && p.IsKey && !entity.HasClientKey()
                ? $"{p.PascalKey} = Guid.NewGuid()"
                : $"{p.PascalKey} = {source}.{p.PascalKey}");

        return string.Join($",\n{new string(' ', indent)}", assignments);
    }
}
