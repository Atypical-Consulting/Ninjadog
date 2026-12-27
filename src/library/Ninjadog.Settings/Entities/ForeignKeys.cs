using Ninjadog.Settings.Entities.Properties;

namespace Ninjadog.Settings.Entities;

/// <summary>
/// The naming rule that links the two sides of a one-to-many or one-to-one relationship.
/// </summary>
public static class ForeignKeys
{
    /// <summary>
    /// Determines whether the related entity of a relationship holds a foreign key.
    /// </summary>
    /// <param name="relationship">The relationship.</param>
    /// <returns><see langword="true"/> for OneToMany and OneToOne; nothing is generated for the other types.</returns>
    public static bool HasForeignKey(this NinjadogEntityRelationship relationship)
    {
        return relationship.RelationshipType is NinjadogEntityRelationshipType.OneToMany or NinjadogEntityRelationshipType.OneToOne;
    }

    /// <summary>
    /// Gets the name of the child property that references a parent: the name of the parent, then the name of its key,
    /// such as BookId or CategoryName. When the key already starts with the name of the parent, the name of the key.
    /// </summary>
    /// <param name="parentName">The name of the parent entity.</param>
    /// <param name="parent">The parent entity.</param>
    /// <returns>The name, which is compared without regard to case.</returns>
    public static string GetName(string parentName, NinjadogEntity parent)
    {
        var key = parent.Properties.First(p => p.Value.IsKey).Key;
        return key.StartsWith(parentName, StringComparison.OrdinalIgnoreCase)
            ? key
            : $"{parentName}{char.ToUpperInvariant(key[0])}{key[1..]}";
    }

    /// <summary>
    /// Finds the child property that references a parent: the one named by <see cref="GetName"/>, else {Parent}Id.
    /// </summary>
    /// <param name="parentName">The name of the parent entity.</param>
    /// <param name="parent">The parent entity.</param>
    /// <param name="child">The child entity.</param>
    /// <returns>The name of the property as configured, or <see langword="null"/> when the child has none.</returns>
    public static string? Find(string parentName, NinjadogEntity parent, NinjadogEntity child)
    {
        return Find(GetName(parentName, parent)) ?? Find($"{parentName}Id");

        string? Find(string name) => child.Properties
            .FirstOrDefault(p => !p.Value.IsKey && p.Key.Equals(name, StringComparison.OrdinalIgnoreCase)).Key;
    }
}
