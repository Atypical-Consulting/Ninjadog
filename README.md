![Ninjadog banner](https://raw.githubusercontent.com/Atypical-Consulting/Ninjadog/dev/.github/banner.png)

# Ninjadog

> **Your LLM writes 20 lines of JSON. Ninjadog writes the CRUD Web API, and always the same one.**

<!-- Badges: Row 1 — Identity -->
[![Atypical-Consulting - ninjadog](https://img.shields.io/static/v1?label=Atypical-Consulting&message=ninjadog&color=blue&logo=github)](https://github.com/Atypical-Consulting/ninjadog)
[![NuGet](https://img.shields.io/nuget/v/Ninjadog?logo=nuget)](https://www.nuget.org/packages/Ninjadog)
[![.NET 11](https://img.shields.io/badge/.NET-11.0-purple?logo=dotnet)](https://dotnet.microsoft.com/)
[![stars - ninjadog](https://img.shields.io/github/stars/Atypical-Consulting/ninjadog?style=social)](https://github.com/Atypical-Consulting/ninjadog)
[![forks - ninjadog](https://img.shields.io/github/forks/Atypical-Consulting/ninjadog?style=social)](https://github.com/Atypical-Consulting/ninjadog)

<!-- Badges: Row 2 — Activity -->
[![License](https://img.shields.io/badge/License-Apache_2.0-blue.svg)](https://opensource.org/licenses/Apache-2.0)
[![GitHub tag](https://img.shields.io/github/tag/Atypical-Consulting/ninjadog?include_prereleases=&sort=semver&color=blue)](https://github.com/Atypical-Consulting/ninjadog/releases/)
[![issues - ninjadog](https://img.shields.io/github/issues/Atypical-Consulting/ninjadog)](https://github.com/Atypical-Consulting/ninjadog/issues)
[![GitHub pull requests](https://img.shields.io/github/issues-pr/Atypical-Consulting/ninjadog)](https://github.com/Atypical-Consulting/ninjadog/pulls)
[![GitHub last commit](https://img.shields.io/github/last-commit/Atypical-Consulting/ninjadog)](https://github.com/Atypical-Consulting/ninjadog/commits/dev)

---

A language model can write a CRUD API by hand, but each run gives a different one, and you have to review all of it. Ninjadog splits the work. The model, or you, describes the data in `ninjadog.json`. A .NET tool with no model inside turns that file into a complete Web API with its tests. You review the JSON.

## Table of Contents

- [Quick Start](#quick-start)
- [Use It from an Agent](#use-it-from-an-agent)
- [What It Guarantees](#what-it-guarantees)
- [What Gets Generated](#what-gets-generated)
- [Limits](#limits)
- [Commands](#commands)
- [Upgrading to 2.0](#upgrading-to-20)
- [Tech Stack](#tech-stack)
- [Documentation](#documentation)
- [Roadmap](#roadmap)
- [Contributing](#contributing)
- [License](#license)

## Quick Start

You need the [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0). It also builds and runs the generated app, which targets .NET 10.

```bash
dotnet tool install -g Ninjadog
mkdir Bookshop && cd Bookshop
```

Create `ninjadog.json`:

```json
{
  "config": {
    "name": "Bookshop",
    "version": "1.0.0",
    "description": "Books and their authors",
    "rootNamespace": "Bookshop"
  },
  "entities": {
    "Author": {
      "properties": {
        "Id": { "type": "Guid", "isKey": true },
        "Name": { "type": "string", "required": true, "maxLength": 100 }
      },
      "relationships": {
        "Books": { "relatedEntity": "Book", "relationshipType": "OneToMany" }
      }
    },
    "Book": {
      "properties": {
        "Id": { "type": "int", "isKey": true },
        "Title": { "type": "string", "required": true },
        "Price": { "type": "decimal", "min": 0 },
        "AuthorId": { "type": "Guid", "required": true }
      }
    }
  }
}
```

Generate the project, run its tests, start it:

```bash
ninjadog build
dotnet test
dotnet run --project src/Bookshop.CrudWebAPI
```

From another terminal:

```bash
curl http://localhost:5084/authors   # 401: nothing is public unless you say so

curl -X POST http://localhost:5084/api/auth/register -H "Content-Type: application/json" -d '{"email":"ada@example.com","password":"correct-horse","confirmPassword":"correct-horse"}'
TOKEN=$(curl -s -X POST http://localhost:5084/api/auth/login -H "Content-Type: application/json" -d '{"email":"ada@example.com","password":"correct-horse"}' | sed 's/.*"token":"\([^"]*\)".*/\1/')

curl -X POST http://localhost:5084/authors -H "Authorization: Bearer $TOKEN" -H "Content-Type: application/json" -d '{"name":"Ursula K. Le Guin"}'
curl http://localhost:5084/authors -H "Authorization: Bearer $TOKEN"
```

Each user sees only the rows that they created. One line per entity changes that: `"access": { "read": "public", "write": "admin" }`.

Swagger UI is at <http://localhost:5084/swagger>. The data is in a SQLite file.

## Use It from an Agent

Ninjadog has an MCP server (`ninjadog mcp`) and a skill that teaches an agent the loop: read the schema, write the JSON, validate, build, run the tests. Install the tool first: `dotnet tool install -g Ninjadog`. The MCP server and the skill need version 2.0.

**Claude Code, skill and MCP server together:**

```bash
claude plugin marketplace add Atypical-Consulting/Ninjadog
claude plugin install ninjadog@ninjadog
```

**Claude Code, MCP server only:**

```bash
claude mcp add ninjadog -- ninjadog mcp
```

**Any other MCP client:**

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

An agent without MCP can use the command line: `ninjadog validate --json` and `ninjadog build --json` print one JSON report. See [Agents and MCP](https://github.com/Atypical-Consulting/Ninjadog/blob/dev/docs/agents.md).

## What It Guarantees

| Guarantee | What it means | What it does not mean |
|---|---|---|
| **Same input, same files** | The same tool version and the same `ninjadog.json` give the same bytes. No date, no random value, no model. | Another version of Ninjadog may generate other code. Pin the version if you need the same files. |
| **Your edits are not lost** | `ninjadog.lock.json` records the hash of each generated file. If you edited one, the build stops, writes nothing and exits with 3. | `--force` overwrites your edits. Without the lock file, Ninjadog treats every file that differs as yours. |
| **Your files are not touched** | Ninjadog changes and deletes only files that it generated. | A new file of yours at a path that Ninjadog needs is a conflict, not a merge. |
| **Exit codes tell the truth** | 0 done, 1 invalid or failed, 2 no config file, 3 conflict or drift. | Exit code 0 means the files are written. `dotnet build` and `dotnet test` say whether your whole project works. |

In CI, `ninjadog build --check` writes nothing and exits with 3 when the committed code does not match `ninjadog.json`.

## What Gets Generated

The quick start above gives two projects and a solution:

- **A Web API** with, for each entity, `POST`, `GET` one, `GET` list, `PUT` and `DELETE`. Lists have paging, sorting and filters. A `OneToMany` relationship adds a nested route such as `/authors/{id}/books`.
- **Accounts and access**: register, login, JWT tokens. Each entity is private to the user who creates its rows, unless its `access` says `public`, `users` or `admin`.
- **The layers behind it**: requests and responses, validators, services, repositories, SQL to create the tables.
- **Integration tests** that call the real API over HTTP, each on its own database.
- **The rest**: Swagger UI, health checks, `Dockerfile`, `docker-compose.yml`, `.http` file.

Options in `ninjadog.json` add rate limiting, API versioning, CORS, soft delete, audit columns, enums, seed data and Native AOT. The database is SQLite, PostgreSQL or SQL Server.

The full HTTP contract is in [The Generated API](https://github.com/Atypical-Consulting/Ninjadog/blob/dev/docs/generated-api.md).

**Your own code** goes in new files next to the generated ones. Most generated types are `partial`, and a new endpoint class is found without registration. See [Add your own code](https://github.com/Atypical-Consulting/Ninjadog/blob/dev/docs/generated-api.md#add-your-own-code).

## Limits

- There is one template: a CRUD Web API with FastEndpoints and Dapper. If your API is mostly business rules, Ninjadog gives you little.
- Generated apps target .NET 10. The tool needs .NET 11.
- Relationships are `OneToMany` and `OneToOne`, through a foreign key that you declare. `ManyToMany` generates nothing: declare the join entity yourself.
- Access has four levels: `public`, `users`, `owner`, `admin`. There are no teams, no shared rows and no other roles in the generated endpoints.
- Accounts have no password reset, no email verification and no refresh token. For these, use an identity provider.
- `ninjadog build` does not migrate a database that exists. It warns you, `ninjadog evolve` writes the SQL, and you run it.
- `ninjadog ui`, the web editor for `ninjadog.json`, is frozen: it still works, but it gets no new features.

## Commands

| Command | What it does |
|---|---|
| `ninjadog init` | Create a starter `ninjadog.json` and its JSON schema |
| `ninjadog validate` | Check `ninjadog.json` |
| `ninjadog build` | Generate the code |
| `ninjadog add-entity <Name>` | Add an entity with an `Id` |
| `ninjadog evolve` | Write the SQL for a schema change |
| `ninjadog update` | Refresh `ninjadog.schema.json` |
| `ninjadog mcp` | Start the MCP server |
| `ninjadog ui` | Open the web editor (frozen) |
| `ninjadog docs` | Open the documentation |

Options and exit codes are in the [CLI reference](https://github.com/Atypical-Consulting/Ninjadog/blob/dev/docs/cli.md).

## Upgrading to 2.0

Version 2.0 needs .NET 11, and it changes the generated code and API. A project made with 1.x has no lock file, so its first `ninjadog build` reports conflicts and writes nothing. Read [Upgrading to 2.0](https://github.com/Atypical-Consulting/Ninjadog/blob/dev/docs/upgrading.md) before you run `--force`.

## Tech Stack

| Part | Technology |
|---|---|
| Tool | .NET 11, Spectre.Console, the MCP C# SDK, JsonSchema.Net |
| Generated API | .NET 10, FastEndpoints, FluentValidation, Dapper, Serilog |
| Generated tests | xUnit, `WebApplicationFactory` |
| Databases | SQLite, PostgreSQL, SQL Server |
| Tests of the tool | xUnit, Verify, Shouldly, Playwright |

## Documentation

- [Getting Started](https://github.com/Atypical-Consulting/Ninjadog/blob/dev/docs/getting-started.md)
- [Agents and MCP](https://github.com/Atypical-Consulting/Ninjadog/blob/dev/docs/agents.md)
- [Configuration](https://github.com/Atypical-Consulting/Ninjadog/blob/dev/docs/configuration.md)
- [Validation](https://github.com/Atypical-Consulting/Ninjadog/blob/dev/docs/validation.md)
- [CLI](https://github.com/Atypical-Consulting/Ninjadog/blob/dev/docs/cli.md)
- [The Generated API](https://github.com/Atypical-Consulting/Ninjadog/blob/dev/docs/generated-api.md)
- [Upgrading to 2.0](https://github.com/Atypical-Consulting/Ninjadog/blob/dev/docs/upgrading.md)
- [Architecture](https://github.com/Atypical-Consulting/Ninjadog/blob/dev/docs/architecture.md)

## Roadmap

- [x] Deterministic output and a lock file
- [x] MCP server, skill and Claude Code plugin
- [x] PostgreSQL and SQL Server

The [issues](https://github.com/Atypical-Consulting/ninjadog/issues) have the rest.

## Contributing

Contributions are welcome. Open a pull request against `dev`, with [Conventional Commits](https://www.conventionalcommits.org/).

```bash
git clone https://github.com/Atypical-Consulting/ninjadog.git
cd ninjadog
dotnet run build.cs -- test
```

See [Contributing](https://github.com/Atypical-Consulting/Ninjadog/blob/dev/docs/contributing.md) for where things are and how the snapshot tests work.

## License

Apache License 2.0. See [LICENSE](https://github.com/Atypical-Consulting/Ninjadog/blob/dev/LICENSE).

<!-- portfolio-nugetkeep:start -->
---
Built by [Atypical Consulting](https://www.atypical.consulting). We also make
[NuGetKeep](https://nugetkeep.com/?utm_source=github-readme&utm_medium=readme&utm_campaign=launch-2026-07),
a self-hosted NuGet server with supply-chain quarantine.
<!-- portfolio-nugetkeep:end -->
