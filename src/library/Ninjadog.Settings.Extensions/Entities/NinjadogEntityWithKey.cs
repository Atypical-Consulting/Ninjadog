namespace Ninjadog.Settings.Extensions.Entities;

/// <summary>
/// Represents a Ninjadog entity along with its key.
/// This record extends <see cref="NinjadogEntity"/> by associating it with a specific key,
/// enabling more specific template generation based on the key-value relationship.
/// </summary>
/// <param name="Key">The key of the entity.</param>
/// <param name="Properties">The properties of the entity.</param>
/// <param name="Relationships">The relationships between this entity and other entities.</param>
/// <param name="SeedData">The seed data rows to insert when initializing the database.</param>
/// <param name="Access">Who can use the endpoints.</param>
public sealed record NinjadogEntityWithKey(
    string Key,
    NinjadogEntityProperties Properties,
    NinjadogEntityRelationships? Relationships,
    List<Dictionary<string, object>>? SeedData = null,
    NinjadogEntityAccess? Access = null)
    : NinjadogEntity(Properties, Relationships, SeedData, Access)
{
    /// <summary>
    /// Gets the string tokens generated from the entity key.
    /// </summary>
    public StringTokens StringTokens => new(Key);
}
