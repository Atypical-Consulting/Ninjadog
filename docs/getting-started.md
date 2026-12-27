---
title: Getting Started
description: "Install Ninjadog, write a ninjadog.json, generate a .NET CRUD Web API, run it and change it."
layout: default
nav_order: 2
---

# Getting Started
{: .no_toc }

1. TOC
{:toc}

---

## Install

You need the [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0). It also builds and runs the generated app, which targets .NET 10.

```bash
dotnet tool install -g Ninjadog
ninjadog --version
```

To let an agent do the rest of this page, see [Agents and MCP](/Ninjadog/agents).

## Create a project

```bash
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

`ninjadog init` can create a starter file for you.

## Generate it

```bash
ninjadog validate
ninjadog build
```

You get this:

```
Bookshop/
  ninjadog.json              you write this
  ninjadog.lock.json         the hash of each generated file
  Bookshop.slnx
  src/
    Bookshop.CrudWebAPI/     the Web API
    Bookshop.IntegrationTests/
```

## Run it

```bash
dotnet test
dotnet run --project src/Bookshop.CrudWebAPI
```

The API listens on `http://localhost:5084`, and Swagger UI is at `/swagger`. From another terminal:

```bash
curl -X POST http://localhost:5084/authors -H "Content-Type: application/json" -d '{"name":"Ursula K. Le Guin"}'
curl http://localhost:5084/authors
```

The routes, status codes and list parameters are in [The Generated API](/Ninjadog/generated-api).

## Change it

Change `ninjadog.json`, then build again. For a new entity:

```bash
ninjadog add-entity Review
ninjadog build
dotnet test
```

`build` updates the files that changed, creates the new ones, and deletes those of an entity that you removed.

Do not edit the generated files: the next build would stop with a conflict. Put your code in [separate files](/Ninjadog/generated-api#add-your-own-code).

{: .warning }
> `build` does not migrate a database that exists. During development, delete the `.db` file. For a database that you keep, use [`ninjadog evolve`](/Ninjadog/cli#evolve), and run it once before the first change.

## Commit it

Commit `ninjadog.json`, `ninjadog.lock.json` and the generated code. In CI, check that they match:

```bash
ninjadog build --check
```
