using Ninjadog.Settings;
using Ninjadog.Settings.Config;
using Ninjadog.Settings.Extensions.Entities;
using Ninjadog.Settings.Extensions.Entities.Properties;
using Ninjadog.Templates.CrudWebAPI.Template;
using Ninjadog.Templates.CrudWebAPI.Template.Database;

namespace Ninjadog.Evolution.Migrations;

/// <summary>
/// Generates SQL migration operations from a schema diff.
/// The table definitions come from the templates, so a migrated database has the schema of a new one.
/// </summary>
public static class MigrationSqlGenerator
{
    /// <summary>
    /// Generates migration operations for the given schema diff.
    /// </summary>
    /// <param name="diff">The schema diff to generate SQL for.</param>
    /// <param name="settings">The current settings, used for provider and entity context.</param>
    /// <returns>A list of migration operations.</returns>
    public static IReadOnlyList<MigrationOperation> Generate(SchemaDiff diff, NinjadogSettings settings)
    {
        ArgumentNullException.ThrowIfNull(diff);
        ArgumentNullException.ThrowIfNull(settings);

        if (diff.ConfigChanges.DatabaseProviderChanged)
        {
            var (before, after) = (diff.ConfigChanges.OldDatabaseProvider, diff.ConfigChanges.NewDatabaseProvider);
            var advice = $"""
                -- No statement can move a database from {before} to {after}.
                -- Run 'ninjadog build': the generated project creates the tables. Then copy the data.
                """;
            return [new MigrationOperation($"Database provider changed ({before} -> {after})", advice, IsWarning: true)];
        }

        return [.. new Generator(diff, settings).Generate()];
    }

    private sealed class Generator(SchemaDiff diff, NinjadogSettings settings)
    {
        private readonly NinjadogConfiguration _config = settings.Config;
        private readonly string _provider = settings.Config.DatabaseProvider;
        private readonly List<NinjadogEntityWithKey> _entities = settings.Entities.FromKeys().ParentsFirst();
        private readonly HashSet<string> _addedEntities = [.. diff.AddedEntities.Select(e => e.EntityKey)];

        private string AddKeyword => _provider == "sqlserver" ? "ADD" : "ADD COLUMN";

        internal IEnumerable<MigrationOperation> Generate()
        {
            // Parents first, so that a foreign key always finds its table.
            return _entities.Where(e => _addedEntities.Contains(e.Key)).Select(CreateTable)
                .Concat(diff.ModifiedEntities.SelectMany(AlterTable))
                .Concat(diff.EntityChanges.Where(e => e.Kind != ChangeKind.Removed).SelectMany(ChangeRelationships))
                .Concat(diff.RemovedEntities.Select(DropTable))
                .Concat(ChangeFeatures());
        }

        private static string Table(string entityKey)
        {
            return new NinjadogEntityWithKey(entityKey, [], null).StringTokens.Models;
        }

        private static MigrationOperation Todo(string description, string reason)
        {
            return new MigrationOperation(description, $"-- {reason}", IsWarning: true);
        }

        private string Quote(string name)
        {
            return DatabaseProviderHelper.Quote(name, _provider);
        }

        private MigrationOperation CreateTable(NinjadogEntityWithKey entity)
        {
            return new MigrationOperation(
                $"Create table {Table(entity.Key)}",
                TableSql.CreateTable(entity, _entities, _config) + ";");
        }

        private MigrationOperation DropTable(EntityDiff entity)
        {
            var table = Table(entity.EntityKey);
            var sql = $"DROP TABLE IF EXISTS {Quote(table)}{(_provider == "postgresql" ? " CASCADE" : string.Empty)};";

            return new MigrationOperation(
                $"Drop table {table}",
                DropConstraints(table, null) + sql);
        }

        private IEnumerable<MigrationOperation> AlterTable(EntityDiff diffOfEntity)
        {
            var entity = _entities.Single(e => e.Key == diffOfEntity.EntityKey);

            return diffOfEntity.AddedProperties.Select(p => AddColumn(entity, p))
                .Concat(diffOfEntity.RemovedProperties.Select(p => DropColumn(entity.StringTokens.Models, new(p.PropertyName, p.Before!))))
                .Concat(diffOfEntity.ModifiedProperties.SelectMany(p => AlterColumn(entity, p)));
        }

        private MigrationOperation AddColumn(NinjadogEntityWithKey entity, PropertyDiff change)
        {
            var table = entity.StringTokens.Models;
            var property = new NinjadogEntityPropertyWithKey(change.PropertyName, change.After!);
            var parents = entity.GetParents(_entities).Where(x => x.ForeignKey.Key == property.Key).ToList();
            var defaultValue = parents.Count > 0 ? null : DefaultValue(property.Type);

            // Without a default, the database refuses the column as long as the table has rows. That is
            // better than an invented date or a key that points to nothing.
            var isBlocked = property.Required && defaultValue is null;
            var sql = $"ALTER TABLE {Quote(table)} {AddKeyword} {TableSql.Column(property, parents.Count > 0, _provider)}"
                + (property.Required && defaultValue is not null ? $" DEFAULT {defaultValue}" : string.Empty)
                + string.Concat(parents.Select(x => $" {TableSql.References(x.Parent, _provider)}"))
                + ";";

            return new MigrationOperation(
                $"Add column {property.PascalKey} to {table}",
                isBlocked ? $"-- The column is required and has no default value: this fails if the table has rows (on SQLite, always).\n{sql}" : sql,
                IsWarning: isBlocked);
        }

        private MigrationOperation DropColumn(string table, NinjadogEntityPropertyWithKey property)
        {
            return new MigrationOperation(
                $"Drop column {property.PascalKey} from {table}",
                DropConstraints(table, property.PascalKey) + $"ALTER TABLE {Quote(table)} DROP COLUMN {Quote(property.PascalKey)};");
        }

        private IEnumerable<MigrationOperation> AlterColumn(NinjadogEntityWithKey entity, PropertyDiff change)
        {
            var table = entity.StringTokens.Models;
            var (before, after) = (change.Before!, change.After!);
            var name = new NinjadogEntityPropertyWithKey(change.PropertyName, after).PascalKey;

            if (before.IsKey != after.IsKey)
            {
                yield return Todo($"Change the key of {table} ({name})", "The primary key changed: the table must be created again.");
                yield break;
            }

            var indexed = after.IsKey || entity.GetParents(_entities).Any(x => x.ForeignKey.Key == change.PropertyName);
            var type = DatabaseProviderHelper.MapToDbType(after.Type, _provider, indexed);
            var typeChanged = type != DatabaseProviderHelper.MapToDbType(before.Type, _provider, indexed);
            var requiredChanged = !after.IsKey && before.Required != after.Required;
            if (!typeChanged && !requiredChanged)
            {
                yield break;
            }

            var description = $"Change column {name} in {table} ({Describe(before)} -> {Describe(after)})";
            var alter = $"ALTER TABLE {Quote(table)} ALTER COLUMN {Quote(name)}";
            switch (_provider)
            {
                case "postgresql":
                    List<string> statements = [];
                    if (typeChanged)
                    {
                        statements.Add($"{alter} TYPE {type} USING {Quote(name)}::{type};");
                    }

                    if (requiredChanged)
                    {
                        statements.Add($"{alter} {(after.Required ? "SET" : "DROP")} NOT NULL;");
                    }

                    yield return new MigrationOperation(description, string.Join('\n', statements));
                    break;

                case "sqlserver":
                    yield return new MigrationOperation(
                        description, $"{alter} {type}{(after.Required || after.IsKey ? " NOT NULL" : " NULL")};");
                    break;

                default:
                    yield return Todo(description, "SQLite does not support ALTER COLUMN: the table must be created again.");
                    break;
            }

            static string Describe(Settings.Entities.Properties.NinjadogEntityProperty property)
                => property.Type + (property.Required ? " required" : string.Empty);
        }

        private IEnumerable<MigrationOperation> ChangeRelationships(EntityDiff parentDiff)
        {
            var parent = _entities.Single(e => e.Key == parentDiff.EntityKey);

            foreach (var change in parentDiff.RelationshipChanges)
            {
                if (change.Kind == ChangeKind.Removed)
                {
                    yield return Todo(
                        $"Remove the relationship {parent.Key}.{change.RelationshipName}",
                        "If a foreign key enforced it, the database still does: drop it if you do not want it.");
                    continue;
                }

                // A new table, or a new column, already has its foreign key.
                var child = _entities.FirstOrDefault(e => e.Key == change.After!.RelatedEntity);
                var foreignKey = child?.GetParents(_entities).FirstOrDefault(x => x.Parent.Key == parent.Key).ForeignKey;
                if (foreignKey is null
                    || _addedEntities.Contains(child!.Key)
                    || diff.ModifiedEntities.Any(e => e.EntityKey == child.Key && e.AddedProperties.Any(p => p.PropertyName == foreignKey.Key)))
                {
                    continue;
                }

                var description = $"Add a foreign key from {child.StringTokens.Models}.{foreignKey.PascalKey} to {parent.StringTokens.Models}";
                var constraint = $"FOREIGN KEY ({Quote(foreignKey.PascalKey)}) {TableSql.References(parent, _provider)}";
                yield return _provider == "sqlite"
                    ? Todo(description, "SQLite cannot add a foreign key to a column: the table must be created again.")
                    : new MigrationOperation(description, $"ALTER TABLE {Quote(child.StringTokens.Models)} ADD {constraint};");
            }
        }

        private IEnumerable<MigrationOperation> ChangeFeatures()
        {
            var changes = diff.ConfigChanges;
            return
            [
                .. changes.SoftDeleteChanged
                    ? ChangeFeature("soft delete", changes.SoftDeleteEnabled == true, softDelete: true)
                    : [],
                .. changes.AuditingChanged
                    ? ChangeFeature("auditing", changes.AuditingEnabled == true, softDelete: false)
                    : [],
            ];
        }

        private IEnumerable<MigrationOperation> ChangeFeature(string feature, bool enabled, bool softDelete)
        {
            var columns = TableSql.FeatureColumns(_config with { SoftDelete = softDelete, Auditing = !softDelete }).ToList();

            foreach (var table in _entities.Where(e => !_addedEntities.Contains(e.Key)).Select(e => e.StringTokens.Models))
            {
                var statements = columns.Select(c => enabled
                    ? $"ALTER TABLE {Quote(table)} {AddKeyword} {Quote(c.Name)} {c.Definition}{(c.Name == "CreatedAt" ? CreatedAtDefault(table) : string.Empty)};"
                    : DropColumn(table, new(c.Name, new("DateTime"))).Sql);

                yield return new MigrationOperation(
                    $"{(enabled ? "Enable" : "Disable")} {feature} on {table}",
                    string.Join('\n', statements),
                    IsWarning: !enabled);
            }
        }

        // The rows that exist get the date of the migration. SQLite only accepts a constant here.
        private string CreatedAtDefault(string table)
        {
            var now = DatabaseProviderHelper.GetNowFunction(_provider);
            return _provider == "sqlite"
                ? $" DEFAULT '1970-01-01 00:00:00';\nUPDATE {Quote(table)} SET {Quote("CreatedAt")} = {now}"
                : $" DEFAULT {now}";
        }

        // SQL Server refuses to drop a column or a table that a constraint uses, and it named these itself.
        private string DropConstraints(string table, string? column)
        {
            if (_provider != "sqlserver")
            {
                return string.Empty;
            }

            var variable = $"@drop_{table}_{column}";
            var tableId = $"OBJECT_ID(N'{Quote(table)}')";
            var constraints = column is null
                ? $"SELECT object_id, parent_object_id FROM sys.foreign_keys WHERE referenced_object_id = {tableId}"
                : $"SELECT object_id, parent_object_id FROM sys.default_constraints WHERE parent_object_id = {tableId} "
                    + $"AND parent_column_id = COLUMNPROPERTY({tableId}, N'{column}', 'ColumnId')\n    UNION "
                    + $"SELECT constraint_object_id, parent_object_id FROM sys.foreign_key_columns WHERE parent_object_id = {tableId} "
                    + $"AND parent_column_id = COLUMNPROPERTY({tableId}, N'{column}', 'ColumnId')";

            return $"""
                DECLARE {variable} NVARCHAR(MAX) = N'';
                SELECT {variable} += N'ALTER TABLE ' + QUOTENAME(OBJECT_NAME(parent_object_id)) + N' DROP CONSTRAINT ' + QUOTENAME(OBJECT_NAME(object_id)) + N';'
                FROM ({constraints}) AS used;
                EXEC({variable});

                """;
        }

        private string? DefaultValue(string type)
        {
            return CSharp.TypeName(type) switch
            {
                "string" => "''",
                "bool" => _provider == "postgresql" ? "FALSE" : "0",
                var name when CSharp.IsNumeric(name) || CSharp.IsEnum(type) => "0",
                _ => null
            };
        }
    }
}
