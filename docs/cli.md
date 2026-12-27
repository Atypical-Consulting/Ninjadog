---
title: CLI
description: "All commands, options and exit codes of the ninjadog command line tool."
layout: default
nav_order: 6
---

# CLI Reference
{: .no_toc }

1. TOC
{:toc}

---

## Install and update

```bash
dotnet tool install -g Ninjadog
dotnet tool update -g Ninjadog
ninjadog --version
```

The tool needs .NET 11. NuGet is the only channel.

`ninjadog --help` lists the commands, and `ninjadog <command> --help` lists the options of one.

## Exit codes

| Code | `build` and `validate` |
|---|---|
| 0 | Done |
| 1 | The configuration is invalid, an option is unknown, or something failed |
| 2 | `ninjadog.json` does not exist |
| 3 | `build` only: a generated file was edited by hand, or `--check` found a difference |

The other commands return 0 or 1. `evolve` also returns 2 when the file does not exist.

## init

Creates `ninjadog.json` and `ninjadog.schema.json` in the current directory. It refuses to replace a file that exists.

```bash
ninjadog init --default
```

In a terminal, `init` asks questions. With `--default`, or when the input is not a terminal, it does not.

| Option | Meaning |
|---|---|
| `-n`, `--name <NAME>` | Project name |
| `--namespace <NAMESPACE>` | Root namespace |
| `-u`, `--use-case <USE_CASE>` | `Custom`, `TodoApp` or `RestaurantBooking`: the entities to start with |
| `-t`, `--template <TEMPLATE>` | Template. `CrudWebAPI` is the only one |
| `--default` | No questions |
| `--force` | Replace `ninjadog.json` |

## validate

```bash
ninjadog validate
```

| Option | Meaning |
|---|---|
| `-f`, `--file <PATH>` | Another file |
| `--strict` | Warnings are errors |
| `--json` | Print one JSON report |

The codes are in [Validation](/Ninjadog/validation).

## build

Validates `ninjadog.json` in the current directory, then generates the project.

```bash
ninjadog build
```

| Option | Meaning |
|---|---|
| `--check` | Write nothing. Exit with 3 when the files on disk differ from what `ninjadog.json` gives. Use it in CI |
| `--force` | Overwrite the generated files that were edited by hand, and delete the edited `.cs` files that are no longer needed, such as those of an entity you removed |
| `--json` | Print one JSON [report](/Ninjadog/agents#the-report) |
| `-v`, `--verbose` | List every file |

When `saveGeneratedFiles` is `false`, every build is a dry run.

### The lock file

`build` writes `ninjadog.lock.json` in the output directory. It has the hash of each generated file. **Commit it** with `ninjadog.json` and the code. It decides what the next build does with each file:

| On disk | The build |
|---|---|
| Same as the last build | Updates it, or deletes it when the configuration no longer needs it |
| Edited by hand | Stops. Writes nothing at all, exits with 3 |
| Missing | Creates it again |
| Not in the lock file, and not needed by Ninjadog | Ignores it. It is yours |
| Not in the lock file, at a path that Ninjadog needs, with other content | Stops, as for an edited file |

Line endings do not count: a checkout with CRLF is not an edit.

A build that is killed, or that stops on a disk error, leaves a part of the files. Fix the cause and run it again: the lock file knows which files Ninjadog wrote, even when you change `ninjadog.json` in between.

One output directory belongs to one `ninjadog.json`. **Do not give two configurations the same `outputPath`**: each build deletes the project of the other one.

These files are written once, when they are missing. After that they are yours, and they are not in the lock file: `.gitignore`, `.editorconfig`, `global.json`, `<Name>.slnx` and `appsettings.Development.json`.

When you change `config.name`, the projects get new names. Ninjadog replaces the `.slnx` file if you never changed it. If you did, or if you use your own solution, the build warns you and gives the `dotnet sln` commands to run. It also lists your own files that are still in the directory of the old project: move them.

## add-entity

Adds an entity with an `Id` of type `Guid` to `ninjadog.json`. The name must be in PascalCase. Add the other properties yourself, then run `build`.

```bash
ninjadog add-entity Order
```

## evolve

Writes the SQL that moves a database from the previous configuration to the current one.

```bash
ninjadog evolve --name add_order_total
```

| Option | Meaning |
|---|---|
| `-f`, `--file <PATH>` | Another file |
| `-n`, `--name <NAME>` | Name of the migration |
| `--dry-run` | Print the changes. Write nothing |

The first `ninjadog build` saves the configuration in `.ninjadog/state.json`. After a change of the tables, `build` warns with `MIGRATION` until you run `evolve`, which compares with the saved state and writes a file such as `.ninjadog/migrations/001_add_order_total.sql`. Commit the `.ninjadog` directory.

`evolve` does not run the SQL. **Read it first.** An operation marked as a warning can lose data (`DROP COLUMN`, `DROP TABLE`), can fail on the rows you have (an optional property that becomes required), or is only a comment that says what you must do by hand. SQLite cannot change a column or a foreign key, so the table must be created again.

When you insert, reorder or remove enum values, `evolve` writes the `UPDATE` that gives the stored rows their new numbers. Run it once only.

## update

Rewrites `ninjadog.schema.json` for the installed version. Editors use it for completion, and agents can read it.

```bash
ninjadog update
```

## mcp

Starts the [MCP server](/Ninjadog/agents) on stdin and stdout. An MCP client starts it; you do not run it by hand.

## ui

Opens a web editor for the `ninjadog.json` of the current directory. The editor is frozen: it gets no new features.

| Option | Meaning |
|---|---|
| `-p`, `--port <PORT>` | Port. The default is 5391 |
| `--no-browser` | Do not open the browser |

## docs

Opens this documentation in the browser.
