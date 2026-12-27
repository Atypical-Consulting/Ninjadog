---
title: Upgrading to 2.0
description: "What changes between Ninjadog 1.x and 2.0, and how to build a 1.x project with 2.0."
layout: default
nav_order: 8
---

# Upgrading to 2.0
{: .no_toc }

1. TOC
{:toc}

---

## The tool

- Ninjadog needs **.NET 11**.
- `ninjadog init --from-prompt` is removed. Let your agent write `ninjadog.json`, with the [MCP server](/Ninjadog/agents).
- Homebrew, the install script and the standalone binaries are removed. NuGet is the only channel.
- Validation finds more errors. A file that 1.x accepted can fail: read the message, fix the file.

## The first build of a 1.x project

Version 1.x wrote no lock file. Version 2.0 cannot know which files you edited, so it treats every generated file that differs as yours. **The first `ninjadog build` reports conflicts, writes nothing and exits with 3.** This is expected.

1. Commit everything. The next steps overwrite files, and git is your way back.
2. If you edited generated files, copy those edits into [files of your own](/Ninjadog/generated-api#add-your-own-code). The next step overwrites them.
3. Refresh the schema, check the configuration, and build:

   ```bash
   ninjadog update
   ninjadog validate
   ninjadog build --force
   ```

4. Read `git diff`.
5. Add the new test project to your solution, because Ninjadog does not change a solution that exists. The build prints a `SOLUTION` warning with the command until you do. Replace `Bookshop` with the name of your project:

   ```bash
   dotnet sln add src/Bookshop.IntegrationTests --include-references false
   dotnet test
   ```

6. Commit, with `ninjadog.lock.json`. From now on, `ninjadog build` works without `--force`.

`--force` does not delete a file that 1.x generated and that 2.0 no longer needs. If one of them breaks the compilation, delete it.

## The generated API

**The API is locked by default.** In 1.x, anyone could read everything, and without `auth` anyone could write. In 2.0, each user sees only their own rows. Decide the [`access`](/Ninjadog/configuration#access) of each entity before you build. To keep the behavior of 1.x without `auth`, give every entity `"access": { "read": "public", "write": "public" }`.

Clients of a 1.x API can see these changes:

- A property without `"required": true` is now optional and can be `null`. In 1.x, text and dates were mandatory. Add `"required": true` to the properties that need a value.
- `POST` no longer has the key in its body, except for a `string` key.
- A duplicate key or a broken foreign key gives `409`.
- `pageSize` is at most 100.
- With `auth`, the placeholder secret is gone from `appsettings.json`. Set `Jwt__Secret`, or the app does not start outside Development.

## Your database

Generated apps create missing tables. They do not change a table that exists, and some columns are different in 2.0: an optional property can now be `NULL`, and foreign keys are declared.

During development, delete the `.db` file. For a database that you keep, write the migration by hand: `ninjadog evolve` compares two versions of `ninjadog.json`, and it does not know which SQL version 1.x used.

An entity with the access `owner`, which is the default, has a new column. Add it to each of these tables. In SQL Server, write `ADD` and `NVARCHAR(450)`.

```sql
ALTER TABLE Books ADD COLUMN CreatedBy TEXT;
```

Only an admin sees the rows that exist, until you write the `Id` of a user in `CreatedBy`.

If you have a `.ninjadog/state.json` from 1.x, delete it: the next build writes a new one.

With `auth`, email addresses are now stored in lowercase. Accounts that were registered with uppercase letters cannot log in until you run this once. The table is `AuthUsers` when you have an entity `User`. It fails if two accounts have the same address: decide which one to keep first.

```sql
UPDATE Users SET Email = LOWER(TRIM(Email));
```

The foreign key of a parent has the name of the parent, then the name of its key: `CategoryName` for `Category.Name`. `CategoryId` works too. If a relationship used a property with the bare name of the key, `ninjadog validate` gives the warning `NINJ016`: rename that property.
