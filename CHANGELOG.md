# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/), and this project adheres to [Semantic Versioning](https://semver.org/).

Releases 1.0.4 to 1.4.0 are described on the [releases page](https://github.com/Atypical-Consulting/Ninjadog/releases). From 1.5.0 on, release-please writes this file.

## [2.0.0](https://github.com/Atypical-Consulting/Ninjadog/compare/v1.4.0...v2.0.0) (2026-12-27)


### ⚠ BREAKING CHANGES

* a generated API answers 401 to anonymous requests unless the access of the entity is public.
* a deterministic generator that agents can call ([#409](https://github.com/Atypical-Consulting/Ninjadog/issues/409))
* **mcp:** `init --from-prompt` and the AI chat of the web UI are removed, the configuration is validated strictly, and the generated code and API change. Read docs/upgrading.md before you build a 1.x project.
* the ninjadog tool needs the .NET 11 runtime.

### Features

* a deterministic generator that agents can call ([#409](https://github.com/Atypical-Consulting/Ninjadog/issues/409)) ([f991a13](https://github.com/Atypical-Consulting/Ninjadog/commit/f991a1388d5911134a45147eaf45fbaa97c9822e))
* add Homebrew distribution support ([#334](https://github.com/Atypical-Consulting/Ninjadog/issues/334)) ([8284736](https://github.com/Atypical-Consulting/Ninjadog/commit/82847368f7163ed0fee4968dbae07b9dc856b834))
* **cli:** add --json, --check and --version ([f991a13](https://github.com/Atypical-Consulting/Ninjadog/commit/f991a1388d5911134a45147eaf45fbaa97c9822e))
* **cli:** add `docs` command to open documentation website ([#333](https://github.com/Atypical-Consulting/Ninjadog/issues/333)) ([de77ed4](https://github.com/Atypical-Consulting/Ninjadog/commit/de77ed440b3433e07b903c12e63aed277f6c56ec))
* every generated entity is private by default ([#410](https://github.com/Atypical-Consulting/Ninjadog/issues/410)) ([27c99d1](https://github.com/Atypical-Consulting/Ninjadog/commit/27c99d1c3bc87ddef050858b0ca71e281b158ebb))
* **mcp:** add `ninjadog mcp`, an MCP server for AI agents, with a skill and a Claude Code plugin ([f991a13](https://github.com/Atypical-Consulting/Ninjadog/commit/f991a1388d5911134a45147eaf45fbaa97c9822e))


### Bug Fixes

* **ci:** install Playwright browsers in release workflow ([#332](https://github.com/Atypical-Consulting/Ninjadog/issues/332)) ([55445eb](https://github.com/Atypical-Consulting/Ninjadog/commit/55445eb65dd4ff87cf41e8f5b3629d97d2b2bf19))
* **docs:** auto-inject version from git tag instead of hardcoding ([#331](https://github.com/Atypical-Consulting/Ninjadog/issues/331)) ([df95344](https://github.com/Atypical-Consulting/Ninjadog/commit/df9534408c5792cbe574ec1fd56b6707580e3ab3))
* **evolve:** warn about destructive and failing migrations ([f991a13](https://github.com/Atypical-Consulting/Ninjadog/commit/f991a1388d5911134a45147eaf45fbaa97c9822e))
* **ui:** restore E2E test selectors for card badges ([#335](https://github.com/Atypical-Consulting/Ninjadog/issues/335)) ([45ee407](https://github.com/Atypical-Consulting/Ninjadog/commit/45ee4076d8e7dc24bbfed7a437ff602d686e227f))
* **ui:** ship react-router 8 for real — rebuild the embedded bundle + guard it in CI ([#395](https://github.com/Atypical-Consulting/Ninjadog/issues/395)) ([41cbfd9](https://github.com/Atypical-Consulting/Ninjadog/commit/41cbfd9080c1498ac6c5eaf4728abb2a0bedff8a))
* **ui:** wire up Build button to actually run the engine ([#338](https://github.com/Atypical-Consulting/Ninjadog/issues/338)) ([6431a23](https://github.com/Atypical-Consulting/Ninjadog/commit/6431a2390692ce7dfb071f83ebb847c53ce0a7db))


### Miscellaneous Chores

* follow the portfolio decisions and require .NET 11 ([#407](https://github.com/Atypical-Consulting/Ninjadog/issues/407)) ([7d92050](https://github.com/Atypical-Consulting/Ninjadog/commit/7d920503e8b70a2575eeb4492fe12215a575974e))

## [1.0.3] - 2026-03-11

### Added

- **NuGet CLI tool** — `Ninjadog` is now published on NuGet and installable via `dotnet tool install -g Ninjadog`.
- **GitHub Release workflow** — Tag-based releases now auto-create GitHub Releases with changelog and attached NuGet packages.
- **Pagination** — `GetAll` endpoints support `?page=1&pageSize=10` query parameters, with `Page`, `PageSize`, and `TotalCount` metadata in the response.
- **CLI build command** — `ninjadog build` now executes the engine instead of throwing `NotImplementedException`.
- **Snapshot tests** — 14 Verify snapshot tests cover template output for databases, repositories, mappers, validators, and endpoints with varied entity types.

### Fixed

- **Documentation accuracy** — All docs now match the actual CLI-based implementation (removed references to Roslyn Source Generators, `[Ninjadog]` attribute, and nonexistent CLI options).
- **Code examples** — README endpoint examples updated to use primary constructor injection (matching actual generated code).
- **Generator templates path** — Corrected from `src/library/Ninjadog.Engine/` to `src/templates/Ninjadog.Templates.CrudWebApi/`.
- **Type-aware code generation** — Mapper type strings now match `typeof(T).Name` output (`Guid`, `DateOnly` instead of `System.Guid`, `System.DateOnly`), fixing type-dependent code paths in all 4 mapper templates.
- **Dynamic entity keys** — Repositories, endpoints, and request contracts no longer hardcode `"Id"`. The primary key name and type are resolved from the entity definition, enabling entities with keys like `OrderId` (int) or `BookingRef` (string).
- **Type-aware database schema** — `DatabaseInitializer` generates correct SQLite column types per property (`INTEGER` for int/bool, `REAL` for decimal, `CHAR(36)` for Guid) instead of `TEXT` for everything.
- **Type-aware validation** — Validators skip `.NotEmpty()` for value types (`int`, `bool`, `decimal`) that always have a valid default value.
