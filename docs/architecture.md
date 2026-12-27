---
title: Architecture
description: "How Ninjadog turns ninjadog.json into files: validation, pure generation, then one step that writes to disk."
layout: default
nav_order: 9
---

# Architecture
{: .no_toc }

1. TOC
{:toc}

---

## The pipeline

```mermaid
flowchart LR
    A[ninjadog.json] --> B[Validate]
    B --> C[Generate in memory]
    C --> D[Compare with the disk and the lock file]
    D -->|no conflict| E[Write]
    D -->|conflict| F[Stop, exit code 3]
```

| Step | Type | What it does |
|---|---|---|
| Entry point | `NinjadogBuild` | Runs the steps and returns a `BuildReport`. The CLI, the MCP server and the web UI all call it |
| Validate | `NinjadogConfigValidator` | The JSON schema, then the rules `NINJ001` to `NINJ017` |
| Generate | `NinjadogGenerator` | Settings in, files out, all in memory. It reads no clock, no disk and no network, which is why the output is always the same |
| Write | `ProjectWriter` | The only step that writes. It decides about every file before it writes the first one |

## Why it is built this way

- **No model in the generator.** The model writes the JSON, which is short enough to review. The code comes from templates.
- **No runtime library.** The generated project does not reference Ninjadog. You can stop using it and keep the code.
- **No formatting step.** The templates write the final text, with LF line endings on every system.
- **A lock file instead of protected regions.** Generated files and your files are separate. A hash tells an edited file from an old one.

## The code

| Path | What is there |
|---|---|
| `src/library/Ninjadog.Settings` | The model of `ninjadog.json`, its schema and its validation |
| `src/library/Ninjadog.Engine.Core` | `NinjadogTemplate`, the base class of the templates |
| `src/library/Ninjadog.Engine` | `NinjadogBuild`, `NinjadogGenerator`, `ProjectWriter` |
| `src/library/Ninjadog.Evolution` | The comparison and the SQL of `ninjadog evolve` |
| `src/templates/Ninjadog.Templates.CrudWebApi` | The templates |
| `src/tools/Ninjadog.CLI` | The commands, the MCP server, the web UI |
| `src/tests` | Unit and snapshot tests, and the Playwright tests of the web UI |
