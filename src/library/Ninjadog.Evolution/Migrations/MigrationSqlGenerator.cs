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
    /// <param name="settings">The current settings.</param>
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
        private readonly List<NinjadogEntityWithKey> _previousEntities = diff.Previous.Entities.FromKeys().ParentsFirst();
        private readonly HashSet<string> _addedEntities = [.. diff.AddedEntities.Select(e => e.EntityKey)];

        private string AddKeyword => _provider == "sqlserver" ? "ADD" : "ADD COLUMN";

        internal IEnumerable<MigrationOperation> Generate()
        {
            // Parents first, so that a foreign key always finds its table.
            return _entities.Where(e => _addedEntities.Contains(e.Key)).Select(CreateTable)
                .Concat(diff.ModifiedEntities.SelectMany(AlterTable))
                .Concat(ChangeForeignKeys())
                .Concat(ChangeEnums())
                .Concat(DropTables())
                .Concat(ChangeFeatures())
                .Concat(ChangeOwners());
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

        private IEnumerable<MigrationOperation> DropTables()
        {
            var kept = _previousEntities.Select(e => e.Key).ToHashSet();
            var removed = diff.RemovedEntities.Select(e => e.EntityKey).ToHashSet();

            // Children first, so that no foreign key points to the table that goes.
            foreach (var entity in _previousEntities.Where(e => removed.Contains(e.Key)).Reverse())
            {
                var table = entity.StringTokens.Models;
                var description = $"Drop table {table}";
                var sql = $"DROP TABLE IF EXISTS {Quote(table)}{(_provider == "postgresql" ? " CASCADE" : string.Empty)};";
                var child = _previousEntities.Find(e => e.Key != entity.Key && kept.Contains(e.Key) && e.GetParents(_previousEntities).Any(x => x.Parent.Key == entity.Key));
                if (_provider == "sqlite" && child is not null)
                {
                    yield return Todo(description, $"The foreign key of {child.StringTokens.Models} still points to this table. Create {child.StringTokens.Models} again without it, then run:\n-- {sql}");
                    continue;
                }

                kept.Remove(entity.Key);
                yield return new MigrationOperation(description, DropConstraints(table, null) + sql, IsWarning: true);
            }
        }

        private IEnumerable<MigrationOperation> AlterTable(EntityDiff diffOfEntity)
        {
            var entity = _entities.Single(e => e.Key == diffOfEntity.EntityKey);
            var table = entity.StringTokens.Models;

            if (diffOfEntity.PropertyChanges.Any(IsKeyChange))
            {
                yield return Todo($"Change the key of {table}", "The primary key changed: the table, and those that refer to it, must be created again.");
            }

            foreach (var change in diffOfEntity.PropertyChanges.Where(p => !IsKeyChange(p)).OrderBy(p => p.Kind))
            {
                var operation = change.Kind switch
                {
                    ChangeKind.Added => AddColumn(entity, change),
                    ChangeKind.Removed => DropColumn(diffOfEntity.EntityKey, table, new(change.PropertyName, change.Before!)),
                    _ => AlterColumn(entity, change)
                };

                if (operation is not null)
                {
                    yield return operation;
                }
            }
        }

        private bool IsKeyChange(PropertyDiff change)
        {
            var (before, after) = (change.Before, change.After);
            return (before?.IsKey == true || after?.IsKey == true)
                && (before?.IsKey != after?.IsKey || DbType(before!.Type, true) != DbType(after!.Type, true));
        }

        private string DbType(string type, bool indexed)
        {
            return DatabaseProviderHelper.MapToDbType(type, _provider, indexed);
        }

        private bool WasForeignKey(string entityKey, string propertyName)
        {
            return _previousEntities.Single(e => e.Key == entityKey).GetParents(_previousEntities).Any(x => x.ForeignKey.Key == propertyName);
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

        private MigrationOperation DropColumn(string entityKey, string table, NinjadogEntityPropertyWithKey property)
        {
            var description = $"Drop column {property.PascalKey} from {table}";
            return _provider == "sqlite" && WasForeignKey(entityKey, property.Key)
                ? Todo(description, "SQLite cannot drop a column that has a foreign key: the table must be created again.")
                : new MigrationOperation(description, DropColumnSql(table, property.PascalKey), IsWarning: true);
        }

        private string DropColumnSql(string table, string column)
        {
            return DropConstraints(table, column) + $"ALTER TABLE {Quote(table)} DROP COLUMN {Quote(column)};";
        }

        private MigrationOperation? AlterColumn(NinjadogEntityWithKey entity, PropertyDiff change)
        {
            var table = entity.StringTokens.Models;
            var (before, after) = (change.Before!, change.After!);
            var name = new NinjadogEntityPropertyWithKey(change.PropertyName, after).PascalKey;

            var isForeignKey = entity.GetParents(_entities).Any(x => x.ForeignKey.Key == change.PropertyName);
            var wasForeignKey = WasForeignKey(entity.Key, change.PropertyName);
            var type = DbType(after.Type, isForeignKey);
            var typeChanged = type != DbType(before.Type, wasForeignKey);
            var requiredChanged = !after.IsKey && before.Required != after.Required;
            if (!typeChanged && !requiredChanged)
            {
                return null;
            }

            var description = $"Change column {name} in {table} ({Describe(before)} -> {Describe(after)})";
            if (_provider == "sqlite")
            {
                return Todo(description, "SQLite does not support ALTER COLUMN: the table must be created again.");
            }

            if (typeChanged && wasForeignKey)
            {
                return Todo(description, "A foreign key uses this column: drop it, change the type of both columns, then create it again.");
            }

            List<string> lines = [];
            if (typeChanged && (CSharp.TypeName(before.Type), CSharp.TypeName(after.Type)) is not (("int", "long") or ("float", "double")))
            {
                lines.Add("-- This fails, or loses data, if a value does not fit the new type.");
            }

            if (requiredChanged && after.Required)
            {
                lines.Add($"-- This fails if a row has no {name}: give these rows a value first.");
            }

            var isWarning = lines.Count > 0;
            var alter = $"ALTER TABLE {Quote(table)} ALTER COLUMN {Quote(name)}";
            if (_provider == "sqlserver")
            {
                var constraints = typeChanged ? DropConstraints(table, name) : string.Empty;
                lines.Add($"{constraints}{alter} {type}{(after.Required ? " NOT NULL" : " NULL")};");
            }
            else
            {
                if (typeChanged)
                {
                    lines.Add($"{alter} TYPE {type} USING {Quote(name)}::{type};");
                }

                if (requiredChanged)
                {
                    lines.Add($"{alter} {(after.Required ? "SET" : "DROP")} NOT NULL;");
                }
            }

            return new MigrationOperation(description, string.Join('\n', lines), isWarning);

            static string Describe(Settings.Entities.Properties.NinjadogEntityProperty property)
                => property.Type + (property.Required ? " required" : string.Empty);
        }

        // Compares the foreign keys, not the relationships: two relationships can share one.
        private IEnumerable<MigrationOperation> ChangeForeignKeys()
        {
            foreach (var child in _entities.Where(e => !_addedEntities.Contains(e.Key)))
            {
                var previousChild = _previousEntities.Single(e => e.Key == child.Key);
                var before = previousChild.GetParents(_previousEntities);
                var after = child.GetParents(_entities);
                var table = child.StringTokens.Models;

                // A removed parent, or a removed column, took its foreign key with it.
                foreach (var (parent, foreignKey) in before.Where(x => !Has(after, x)
                    && _entities.Exists(e => e.Key == x.Parent.Key) && child.Properties.ContainsKey(x.ForeignKey.Key)))
                {
                    yield return Todo(
                        $"Remove the foreign key from {table}.{foreignKey.PascalKey} to {parent.StringTokens.Models}",
                        "The database still enforces it: drop it if you do not want it.");
                }

                // A new column already has its foreign key.
                foreach (var (parent, foreignKey) in after.Where(x => !Has(before, x) && previousChild.Properties.ContainsKey(x.ForeignKey.Key)))
                {
                    var description = $"Add a foreign key from {table}.{foreignKey.PascalKey} to {parent.StringTokens.Models}";
                    var sql = $"ALTER TABLE {Quote(table)} ADD FOREIGN KEY ({Quote(foreignKey.PascalKey)}) {TableSql.References(parent, _provider)};";
                    yield return _provider == "sqlite"
                        ? Todo(description, "SQLite cannot add a foreign key to a column: the table must be created again.")
                        : Todo(description, $"This fails if a row refers to a parent that does not exist.\n{sql}");
                }
            }

            static bool Has(
                List<(NinjadogEntityWithKey Parent, NinjadogEntityPropertyWithKey ForeignKey)> foreignKeys,
                (NinjadogEntityWithKey Parent, NinjadogEntityPropertyWithKey ForeignKey) other)
                => foreignKeys.Exists(x => x.Parent.Key == other.Parent.Key && x.ForeignKey.Key == other.ForeignKey.Key);
        }

        // The database has the position of a value, so the rows must follow when the positions change.
        private IEnumerable<MigrationOperation> ChangeEnums()
        {
            foreach (var entity in _entities.Where(e => !_addedEntities.Contains(e.Key)))
            {
                foreach (var property in entity.Properties.FromKeys())
                {
                    if (!diff.Previous.Entities[entity.Key].Properties.TryGetValue(property.Key, out var previousProperty)
                        || diff.Previous.Enums?.GetValueOrDefault(previousProperty.Type) is not { } before
                        || settings.Enums?.GetValueOrDefault(property.Type) is not { } after
                        || after.Take(before.Count).SequenceEqual(before))
                    {
                        continue;
                    }

                    var table = entity.StringTokens.Models;
                    var column = Quote(property.PascalKey);
                    var removed = string.Join(", ", before.Except(after));
                    var cases = before.Select((value, i) => $"WHEN {i} THEN {(after.Contains(value) ? after.IndexOf(value) : "?")}");
                    var sql = $"UPDATE {Quote(table)} SET {column} = CASE {column} {string.Join(' ', cases)} ELSE {column} END;";

                    var reason = removed.Length == 0
                        ? $"Run this once only, together with the new version of the application.\n{sql}"
                        : $"Removed: {removed}. Replace each ? with the number of the value that takes its place, then run this once only:\n-- {sql}";

                    yield return Todo(
                        $"Update {property.PascalKey} in {table}: the values of {property.Type} have other numbers",
                        reason);
                }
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
                    : DropColumnSql(table, c.Name));

                yield return new MigrationOperation(
                    $"{(enabled ? "Enable" : "Disable")} {feature} on {table}",
                    string.Join('\n', statements),
                    IsWarning: !enabled);
            }
        }

        private IEnumerable<MigrationOperation> ChangeOwners()
        {
            foreach (var entity in _entities.Where(e => !_addedEntities.Contains(e.Key)))
            {
                var table = entity.StringTokens.Models;
                var hadOwner = _previousEntities.Single(e => e.Key == entity.Key).GetAccess(diff.Previous.Config.Auth is not null).HasOwner;
                var hasOwner = entity.GetAccess(_config.Auth is not null).HasOwner;
                if (hasOwner == hadOwner)
                {
                    continue;
                }

                yield return hasOwner
                    ? Todo($"Add column CreatedBy to {table}", $"Only an admin has access to the rows that exist, until you give them an owner: the Id of a user.\n{$"ALTER TABLE {Quote(table)} {AddKeyword} {TableSql.OwnerColumn(_provider)};"}")
                    : new MigrationOperation($"Drop column CreatedBy from {table}", DropColumnSql(table, "CreatedBy"), IsWarning: true);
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
