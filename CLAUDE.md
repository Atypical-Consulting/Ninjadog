# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## What is Ninjadog?

Ninjadog is a .NET CLI tool and an MCP server. It generates a complete CRUD Web API, with its integration tests, from one `ninjadog.json`. An LLM (or a person) writes the JSON; there is no model in the generator.

What it sells is determinism. Never break these:

- The same tool version and the same input give the same bytes, on every OS and culture.
- A generated file that was edited by hand is never overwritten or deleted without `--force`. A file that Ninjadog did not generate is never touched.
- The exit codes are true: 0 done, 1 invalid or failed, 2 no config file, 3 conflict or drift.

## Build & Test

`build.cs` at the root is the build ([Isotope](https://github.com/Atypical-Consulting/Isotope)); CI and the release run the same targets.

```bash
# List the targets
dotnet run build.cs

# Unit tests, then the package in artifacts/pkg (each target runs what it needs first)
dotnet run build.cs -- test pack

# Playwright tests (needs pwsh; about 2 minutes)
dotnet run build.cs -- test-e2e

# Rebuild WebUI/dist; fails when it differs from the committed one (needs Node)
dotnet run build.cs -- web-ui

# Install the CLI globally from this working copy
dotnet run build.cs -- install

# Run a single test by name
dotnet test src/tests/Ninjadog.Tests --filter "FullyQualifiedName~RepositoryTemplateTests"

# Run the web-based config builder UI (requires local install)
ninjadog ui --port 5391 --no-browser

# Run a CI job in Docker with act (`test` or `web-ui`; the image cannot run `test-e2e`).
# After a workflow change, check .actrc with local-ci's act_drift.py.
act pull_request -W .github/workflows/ci.yml -e .github/act/pull_request.json -j test
```

After a change under `src/tools/Ninjadog.CLI/WebUI/`, run `web-ui` and commit `dist/`: the CLI embeds the committed files.

## Layout

- `Directory.Build.props` and `Directory.Packages.props` — at the root only, no nested file and no `<Import>`. Package versions live in the second one; `build.cs` reads both.
- `.editorconfig` — the portfolio's house file, then a Ninjadog section with the rules switched off here. No severity above `warning`; warnings fail the build.
- `.claude-plugin/` and `skills/ninjadog/` — the Claude Code plugin: the skill and the MCP server. Check with `claude plugin validate .`
- `docs/` — the Jekyll site. Every complete JSON config in the docs must pass `ninjadog validate --strict`
- `docs/adr/` — the portfolio's decisions, copied byte for byte: never edit them here.

## Architecture

**Pipeline:** `ninjadog.json` → `NinjadogConfigValidator` (JSON schema, then the `NINJ0xx` rules) → `NinjadogGenerator.Generate` (pure: settings in, files out, in memory) → `ProjectWriter.Apply` (compares with the disk and `ninjadog.lock.json`, then writes) → `BuildReport`.

`NinjadogBuild` is the one entry point: the CLI, the web UI and the MCP server all call it.

**Key layers:**
- `Ninjadog.Settings` — the model of `ninjadog.json`, its embedded schema and its validation
- `Ninjadog.Engine.Core` — the `NinjadogTemplate` base class and `NinjadogContentFile`
- `Ninjadog.Engine` — `NinjadogBuild`, `NinjadogGenerator`, `ProjectScaffold` (csproj, slnx), `ProjectWriter` (the only code that writes a generated project)
- `Ninjadog.Evolution` — the diff and the SQL behind `ninjadog evolve`
- `Ninjadog.Templates.CrudWebApi` — the templates, registered in `CrudTemplates`; `CrudTemplateManifest` holds the package versions of the generated project
- `Ninjadog.CLI` — Spectre.Console.Cli commands (`init`, `build`, `validate`, `add-entity`, `evolve`, `update`, `ui`, `docs`, `mcp`), the MCP tools in `Mcp/`, the web UI in `WebUI/` (frozen: fixes only)

**In a template:** no clock, no `Guid.NewGuid()` or random value, no current culture, no dependence on dictionary order, no disk access. Use `CSharp`, `EntityCode`, `TableSql` and `DatabaseProviderHelper` before you write a new helper.

**Adding a new template:** Extend `NinjadogTemplate`, implement `GenerateOne()`, `GenerateMany()` or `GenerateOneByEntity()`, register it in `CrudTemplates.cs`.

**Adding a setting:** the schema (`ninjadog.schema.json`), the settings record, a validation rule when a wrong value could compile badly, and `docs/configuration.md`. The `Rules` text in `Mcp/NinjadogTools.cs` is what agents read: keep it true.

**Entity naming:** `NinjadogEntityWithKey.StringTokens` converts an entity key (e.g. "TodoItem") into all naming variants used in templates (PascalCase, camelCase, plural, endpoint names, etc.).

## Testing

- **xUnit** + **Verify.XUnit** snapshot testing — `.verified.txt` files are committed and must be included with test changes
- **Shouldly** for assertions
- Update snapshots: delete the `.verified.txt` file and re-run the test, then review and commit the new snapshot

## Code Conventions

- Ninjadog targets .NET 11 (`net11.0`); the apps it generates target .NET 10, so both SDKs are needed. C# latest, nullable enabled, implicit usings
- File-scoped namespaces only
- Records for immutable data models
- No copyright headers in `.cs` files (removed, StyleCop file header rules disabled)
- Code analysis enforced at build time (StyleCop, Roslynator, `EnforceCodeStyleInBuild=true`)
- Conventional commits: `feat:`, `fix:`, `chore:`, `docs:`

## Versioning

- **release-please** picks the version from the Conventional Commits on `dev` and keeps one release PR open
- `<Version>` in `Directory.Build.props`, `.release-please-manifest.json` and new `CHANGELOG.md` entries are written by that PR: never edit them by hand
- Merging it tags `vX.Y.Z`, creates the GitHub Release and publishes to NuGet with Trusted Publishing, all in `.github/workflows/release.yml` (the nuget.org policy names this file: do not rename it)
- `install` packs a `0.0.0-local.<timestamp>` version, so NuGet never reuses a cached package

## Branching

- `dev` is the main development branch (PR target)
- Feature branches branch from `dev`

## Feature / Bugfix Workflow

> **🚨 CRITICAL — THIS IS A BLOCKING REQUIREMENT 🚨**
>
> **BEFORE writing, editing, or modifying ANY code file, you MUST complete steps 1-3 below.**
> There are ZERO exceptions to this rule. It applies to:
> - One-line fixes
> - "Trivial" changes
> - Bug fixes the user says are urgent
> - Any change to any `.cs`, `.json`, `.csproj`, or other source file
>
> **If you have already edited a file on `dev` without a worktree, STOP. Revert the change immediately with `git checkout -- <file>`, then start this workflow from step 1.**
>
> Never edit code directly on `dev`. Always use a worktree + feature branch, even for small fixes.

Every feature or bugfix follows this procedure **in order**:

1. **Sync dev** — Before starting any work, ensure `dev` is up to date:
   ```bash
   git checkout dev && git pull origin dev
   ```

2. **Create a worktree FIRST** — Use `git worktree add` (or the `EnterWorktree` tool) to isolate work from the main checkout. This keeps `dev` clean and allows parallel work. **You MUST create the worktree BEFORE writing any code. No exceptions.**

3. **Create a branch** — Branch from `dev` using conventional naming:
   - Features: `feat/<short-description>`
   - Bugfixes: `fix/<short-description>`

4. **Implement & commit** — Only NOW may you edit code. Make one or more focused commits using conventional commit messages (`feat:`, `fix:`, `chore:`, `docs:`). Each commit should be atomic and build successfully.

5. **Update documentation (MANDATORY)** — If the change adds or modifies user-facing behavior, you MUST update the relevant pages under `docs/` (Jekyll site) BEFORE proceeding. **Do NOT skip this step.** Common files to update:
    - `docs/cli.md` — new or changed CLI commands/flags
    - `docs/configuration.md` — new `ninjadog.json` options
    - `docs/validation.md` — new or changed diagnostic codes
    - `docs/generated-api.md` — anything a client of the generated API, or the owner of its code, can see
    - `docs/agents.md` and `skills/ninjadog/SKILL.md` — MCP tools, the report, the agent workflow
    - Create new doc pages when the feature warrants its own section

6. **Run all tests** — Ensure the full test suite passes:
   ```bash
   dotnet run build.cs -- test test-e2e
   ```
   If snapshot tests changed, review and commit the updated `.verified.txt` files.

7. **Simplify & verify (MANDATORY)** — You MUST run `/simplify` to review changed code for reuse, quality, and efficiency. Then launch the UI (`ninjadog ui --port 5391 --no-browser`) and use the browser MCP to test your implementation end-to-end. **Fix any problems found during testing before proceeding. Do NOT skip this step.**

8. **Create a PR (MANDATORY)** — You MUST push the branch and open a pull request targeting `dev` before considering the task complete. **The task is NOT done until the PR exists. Do NOT skip this step.**
   ```bash
   gh pr create --base dev --title "feat: short description" --body "..."
   ```
