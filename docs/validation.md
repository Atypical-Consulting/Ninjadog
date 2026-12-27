---
title: Validation
description: "The checks that Ninjadog runs on ninjadog.json, and what each diagnostic code means."
layout: default
nav_order: 5
---

# Validation
{: .no_toc }

`ninjadog validate` and `ninjadog build` run the same checks. A build with an error in `ninjadog.json` writes nothing.
{: .fs-6 .fw-300 }

1. TOC
{:toc}

---

The JSON schema is checked first. When it passes, the rules below are checked. An **error** stops the build. A **warning** does not, except with `ninjadog validate --strict`.

## File and schema

| Code | Meaning |
|---|---|
| `NOT_FOUND` | The file does not exist |
| `PARSE` | The file is not valid JSON, or a key appears twice |
| `SCHEMA` | The structure is wrong: a missing or unknown property, a wrong type, a value that is not allowed |
| `ERROR` | The build failed for another reason. The message says which |
| `INCOMPLETE` | The build stopped halfway, so some files were written. Fix the cause and run it again |
| `PATH` | MCP only: a path is not allowed |

Two warnings are about the files on disk, not about `ninjadog.json`:

| Code | Meaning |
|---|---|
| `SOLUTION` | Your solution does not list the generated projects. The message has the commands to run |
| `MIGRATION` | The tables changed since the last [`evolve`](/Ninjadog/cli#evolve). The message names the changes |
| `LEFTOVER` | Ninjadog kept files that it no longer needs, because they are yours or were edited |

## Rules

| Code | Level | Meaning |
|---|---|---|
| `NINJ001` | Error | An entity needs exactly one key, of type `Guid`, `int`, `long` or `string` |
| `NINJ002` | Error | A relationship names an entity that does not exist |
| `NINJ003` | Error | Seed data has a field that the entity does not have |
| `NINJ004` | Error | A seed value is missing, does not fit the type of its property, or refers to a parent that has no seed row. In a relationship of an entity with itself, the parent row must come first |
| `NINJ005` | Error | Unknown property type, or `byte[]` with `aot` |
| `NINJ006` | Error | `minLength` is greater than `maxLength` |
| `NINJ007` | Error | `min` is greater than `max` |
| `NINJ010` | Warning | Two seed rows have the same key |
| `NINJ011` | Error | A name is not a valid C# identifier, or is not a valid project name |
| `NINJ012` | Error | Two entities have the same plural, or an entity and an enum have the same name |
| `NINJ013` | Error | A property has a name that the generated class already uses |
| `NINJ014` | Error | A constraint does not fit the type of the property, or `pattern` is not a valid regular expression |
| `NINJ015` | Error | A name would hide a type that the generated code needs |
| `NINJ016` | Warning or error | A relationship generates nothing because the foreign key is missing or the kind is not supported (warning), or the foreign key has the wrong type or belongs to two parents (error) |
| `NINJ017` | Error | Relationships form a cycle, on PostgreSQL or SQL Server |
| `NINJ018` | Error | `access.write` is wider than `access.read` |
| `NINJ019` | Error | A property ends with `Password` or `PasswordHash`. It would be stored as it is and sent back. The generated API has accounts already |
| `NINJ020` | Warning | An entity that only the owner reads has seed data. Seed rows have no owner, so only an admin sees them |

## JSON output

```bash
ninjadog validate --json
```

Each diagnostic has a `code`, a `message`, a `severity` and a `path`. The [exit codes](/Ninjadog/cli#exit-codes) are the same with and without `--json`.
