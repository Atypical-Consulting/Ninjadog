---
title: Agents and MCP
description: "Use Ninjadog from an AI agent: the Claude Code plugin, the MCP server and its five tools, or the command line with JSON output."
layout: default
nav_order: 3
---

# Agents and MCP
{: .no_toc }

The agent writes `ninjadog.json`. Ninjadog writes the code. The agent never has to write, or read back, the CRUD layers.
{: .fs-6 .fw-300 }

1. TOC
{:toc}

---

## Install

Install the tool first. The MCP server and the skill need Ninjadog 2.0 and .NET 11.

```bash
dotnet tool install -g Ninjadog
```

### Claude Code: the plugin

One install gives the skill and the MCP server:

```bash
claude plugin marketplace add Atypical-Consulting/Ninjadog
claude plugin install ninjadog@ninjadog
```

### Claude Code: the MCP server only

```bash
claude mcp add ninjadog -- ninjadog mcp
```

### Any other MCP client

```json
{
  "mcpServers": {
    "ninjadog": {
      "command": "ninjadog",
      "args": ["mcp"]
    }
  }
}
```

If the client cannot find `ninjadog`, give the full path: `~/.dotnet/tools/ninjadog`, or `%USERPROFILE%\.dotnet\tools\ninjadog.exe` on Windows.

## The loop

1. Read the format (`ninjadog_schema`).
2. Write the JSON.
3. Validate it, fix every error, validate again (`ninjadog_validate`).
4. Generate (`ninjadog_build`).
5. Run `dotnet test` in the output directory.

To change the API later, change the JSON and build again. Generated files are not edited: see [Add your own code](/Ninjadog/generated-api#add-your-own-code).

## The tools

The server talks over stdin and stdout. It has five tools.

| Tool | Arguments | What it does |
|---|---|---|
| `ninjadog_schema` | none | Returns the rules, an example and the JSON schema |
| `ninjadog_validate` | `config` | Checks a configuration. Writes nothing |
| `ninjadog_preview` | `config`, optional `paths` | Lists the files that a build would generate, and returns the content of those in `paths`. Writes nothing |
| `ninjadog_build` | `projectDirectory` (absolute), optional `config`, `force`, `check` | Generates the project on disk |
| `ninjadog_evolve` | `projectDirectory` (absolute) | Writes the SQL that moves a database to the current configuration, and returns it. Runs nothing |

With `config`, `ninjadog_build` replaces the whole `ninjadog.json` of the project. It does so only when the configuration is valid, and it puts the previous file back when the build is refused. When the build stops halfway, for example on a full disk, the new file stays: fix the cause and build again. **An entity that is missing from the new `config` loses its generated files**, so an agent must send the full configuration, not only the change. Without `config`, the tool builds the file that is there.

`check` cannot be combined with `config`.

### What the server refuses

- A home directory, or a parent of it, as `projectDirectory`.
- An `outputPath` or a seed CSV file outside the project directory.

`ninjadog_validate` and `ninjadog_preview` do not know the project directory, so they do not read seed CSV files. When there is one, they ignore all seed data, and `ninjadog_build` checks it.

## The report

`ninjadog_build` and `ninjadog build --json` return the same report. The tool adds `nextSteps`.

| Field | Meaning |
|---|---|
| `success` | `false` when something stopped the build, or when `--check` found a difference |
| `digest` | One hash for the whole output. Equal digests mean equal files. `null` when nothing was generated, or when the build stopped halfway |
| `outputDirectory` | Where the files are |
| `dryRun` | `true` when nothing was written |
| `created`, `updated`, `deleted` | Paths. When `diagnostics` has the code `INCOMPLETE`, only what was done before the build stopped |
| `unchanged` | A number |
| `conflicts` | Generated files that someone edited. When it is not empty, nothing was written |
| `diagnostics` | `code`, `message`, `severity` and `path`. The codes are in [Validation](/Ninjadog/validation) |

## When the tables change

A build does not change a database that exists. When the tables are not the same as at the last `evolve`, the report has a `MIGRATION` warning that names the changes, and `nextSteps` says to call `ninjadog_evolve`. Without this step, the API fails on the old tables. The warning comes back at each build until `evolve` has run.

## Without MCP

The commands give the same information:

```bash
ninjadog update            # writes ninjadog.schema.json
ninjadog validate --json
ninjadog build --json
```

The [exit code](/Ninjadog/cli#exit-codes) is enough to decide what to do next.

## Conflicts

A conflict means that a person, or an agent, edited a generated file. `--force` would destroy that edit. Move the edit to a separate file or into `ninjadog.json`, delete the generated file, then build again. Use `--force` only when the edit can be lost.
