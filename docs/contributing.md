---
title: Contributing
description: "Build Ninjadog, run its tests, change a template and update the snapshots."
layout: default
nav_order: 10
---

# Contributing
{: .no_toc }

1. TOC
{:toc}

---

## Build and test

You need the .NET 11 SDK and the .NET 10 SDK.

```bash
git clone https://github.com/Atypical-Consulting/Ninjadog.git
cd Ninjadog
dotnet run build.cs -- test
```

`dotnet run build.cs` lists the other targets. `pack` builds the NuGet package, and `install` installs the tool from your working copy.

## Send a change

1. Fork the repository and create a branch from `dev`.
2. Change the code, with a test.
3. Run `dotnet run build.cs -- test`.
4. Commit with [Conventional Commits](https://www.conventionalcommits.org/): `fix: quote table names`.
5. Open a pull request against `dev`.

## Where to look

| What | Where |
|---|---|
| Templates | `src/templates/Ninjadog.Templates.CrudWebApi/Template/` |
| List of templates | `src/templates/Ninjadog.Templates.CrudWebApi/Setup/CrudTemplates.cs` |
| Validation rules | `src/library/Ninjadog.Settings/Validation/` |
| Commands and MCP server | `src/tools/Ninjadog.CLI/` |
| Tests | `src/tests/Ninjadog.Tests/` |
| Skill and plugin for agents | `skills/ninjadog/`, `.claude-plugin/` |
| This site | `docs/` |

## Snapshot tests

The tests compare what a template generates with a `.verified.txt` file. When you change a template on purpose, delete the `.verified.txt` file, run the test again, read the new file, and commit it.

A template must not use the date, a random value, the culture of the machine or the order of a hash table. The same input must give the same bytes.
