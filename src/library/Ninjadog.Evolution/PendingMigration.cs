using System.Text.Json.Nodes;
using Ninjadog.Evolution.Migrations;
using Ninjadog.Settings;

namespace Ninjadog.Evolution;

/// <summary>
/// What the database needs since the last <c>ninjadog evolve</c>.
/// </summary>
/// <param name="Diff">The changes of the configuration.</param>
/// <param name="Operations">The SQL of these changes.</param>
public sealed record PendingMigration(SchemaDiff Diff, IReadOnlyList<MigrationOperation> Operations)
{
    /// <summary>
    /// Compares a configuration with the saved state.
    /// </summary>
    /// <param name="projectRoot">The directory of ninjadog.json.</param>
    /// <param name="current">The configuration.</param>
    /// <returns>The migration, or null when there is no saved state.</returns>
    public static PendingMigration? Find(string projectRoot, NinjadogSettings current)
    {
        if (SchemaState.Load(projectRoot) is not { } json)
        {
            return null;
        }

        // Seed data does not change a table, and its .csv file may be gone.
        var previous = JsonNode.Parse(json)!;
        foreach (var entity in previous["entities"]!.AsObject().Select(pair => pair.Value!.AsObject()))
        {
            entity.Remove("seedData");
        }

        var diff = SchemaDiffer.Compare(NinjadogSettings.FromJsonString(previous.ToJsonString()), current);
        return new PendingMigration(diff, MigrationSqlGenerator.Generate(diff, current));
    }
}
