---
title: Configuration
description: "Every setting of ninjadog.json: project, database, authentication, rate limiting, versioning, enums, entities, relationships and seed data."
layout: default
nav_order: 4
---

# Configuration
{: .no_toc }

1. TOC
{:toc}

---

## Start here

`ninjadog.json` has three sections: `config`, `entities`, and an optional `enums`. An unknown property is an error, so a typing mistake does not go unnoticed.

The JSON schema is the full reference. `ninjadog init` and `ninjadog update` write it to `ninjadog.schema.json`; with `"$schema": "./ninjadog.schema.json"`, an editor completes and checks the file.

This example uses most settings:

```json
{
  "$schema": "./ninjadog.schema.json",
  "config": {
    "name": "Library",
    "version": "1.0.0",
    "description": "Books and their authors",
    "rootNamespace": "Library",
    "outputPath": ".",
    "saveGeneratedFiles": true,
    "cors": { "origins": ["https://app.example.com"], "methods": ["GET", "POST"], "headers": ["Content-Type", "Authorization"] },
    "features": { "softDelete": true, "auditing": true, "aot": false },
    "database": { "provider": "sqlite" },
    "auth": { "provider": "jwt", "issuer": "https://library.example.com", "audience": "library-api", "tokenExpirationMinutes": 60, "roles": ["Admin", "Editor"], "generateLoginEndpoint": true, "generateRegisterEndpoint": true },
    "rateLimit": { "permitLimit": 100, "windowSeconds": 60, "segmentsPerWindow": 6 },
    "versioning": { "strategy": "UrlPath", "defaultVersion": 1, "prefix": "v" }
  },
  "enums": { "Genre": ["Fiction", "Science", "History"] },
  "entities": {
    "Author": {
      "access": { "read": "public", "write": "admin" },
      "properties": {
        "Id": { "type": "Guid", "isKey": true },
        "Name": { "type": "string", "required": true, "minLength": 2, "maxLength": 100 }
      },
      "relationships": { "Books": { "relatedEntity": "Book", "relationshipType": "OneToMany" } },
      "seedData": [ { "Id": "6f1c0a52-3f0e-4d53-9a55-0c4f6d1b7e01", "Name": "Ada Lovelace" } ]
    },
    "Book": {
      "access": { "read": "public", "write": "admin" },
      "properties": {
        "Id": { "type": "int", "isKey": true },
        "Title": { "type": "string", "required": true },
        "Isbn": { "type": "string", "pattern": "^[0-9]{13}$" },
        "AuthorId": { "type": "Guid", "required": true },
        "Genre": { "type": "Genre" },
        "Price": { "type": "decimal", "min": 0, "max": 999.99 },
        "PublishedOn": { "type": "DateOnly" }
      }
    }
  }
}
```

## config

| Property | Default | Meaning |
|---|---|---|
| `name` | required | Project name. It names the solution and the projects |
| `version` | required | Version of your API, such as `1.0.0` |
| `description` | required | One sentence, shown in Swagger |
| `rootNamespace` | required | Root namespace, such as `Acme.Library` |
| `outputPath` | `.` | Where to generate, relative to `ninjadog.json`. Two configurations must not share it |
| `saveGeneratedFiles` | `true` | `false` makes every build a dry run |

### features

| Property | Default | Meaning |
|---|---|---|
| `softDelete` | `false` | `DELETE` marks the row with `IsDeleted` and `DeletedAt`, and reads skip it |
| `auditing` | `false` | `CreatedAt` and `UpdatedAt` columns. They are in the database, not in the responses |
| `aot` | `false` | Native AOT: `dotnet publish` gives a native binary. No Swagger, no generated clients, no `byte[]` |

### database

| Property | Default | Meaning |
|---|---|---|
| `provider` | `sqlite` | `sqlite`, `postgresql` or `sqlserver` |

The connection string is in the generated `appsettings.json`. That file is generated, so override it with the environment variable `Database__ConnectionString`.

`softDelete`, `auditing`, `aot` and `databaseProvider` can also be written directly under `config`. When both forms are there, the nested one wins.

### cors

Without this block, the API has no CORS policy, and a browser on another origin cannot call it.

| Property | Default | Meaning |
|---|---|---|
| `origins` | required | Scheme, host and port, without a path. `*` allows all |
| `methods` | all | Allowed methods |
| `headers` | all | Allowed headers |

### auth

The generated API has accounts and JWT tokens as soon as one entity is not fully public. This block changes the defaults; you can leave it out. Who can use an entity is in its [`access`](#access).

| Property | Default | Meaning |
|---|---|---|
| `provider` | `jwt` | The only value |
| `issuer` | `https://localhost` | Issuer of the tokens |
| `audience` | `api` | Audience of the tokens |
| `tokenExpirationMinutes` | `60` | Life of a token |
| `roles` | none | Creates one named policy per role, for your own endpoints. The generated ones only know `Admin`, which always exists |
| `generateLoginEndpoint` | `true` | `POST /api/auth/login` |
| `generateRegisterEndpoint` | `true` | `POST /api/auth/register`. Anyone can create an account: set it to `false` if that is not what you want |

A registered user has no role. **The first admin comes from the settings**: when `Admin__Email` and `Admin__Password` are set, the app creates this account at startup, if it does not exist. The generated `docker-compose.yml` reads `ADMIN_EMAIL` and `ADMIN_PASSWORD`. To make another user an admin, write `Admin` in the `Roles` column of the users table.

Login and registration accept 10 requests per minute from one address. Behind a reverse proxy, set `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`, or all your users share one limit.

**The secret is not in the configuration.** Outside Development, the app does not start without `Jwt:Secret`, of at least 32 bytes. Set the environment variable `Jwt__Secret`; the generated `docker-compose.yml` reads `JWT_SECRET`. In Development, the app uses a random secret, so a restart makes the old tokens invalid.

### rateLimit

A limit per client address. A client that goes over it gets `429`.

| Property | Default | Meaning |
|---|---|---|
| `permitLimit` | `100` | Requests per window |
| `windowSeconds` | `60` | Length of the sliding window |
| `segmentsPerWindow` | `6` | Steps in which the window slides |

### versioning

| Property | Default | Meaning |
|---|---|---|
| `strategy` | `UrlPath` | `UrlPath` gives `/v1/books`. `HeaderBased` reads the version from a header |
| `defaultVersion` | `1` | Version of the generated endpoints |
| `prefix` | `v` | Used by `UrlPath` |
| `headerName` | `X-Api-Version` | Used by `HeaderBased` |

## enums

Each enum is a name and a list of values. Use the name as the `type` of a property. In JSON, the API reads and writes an enum **as a number**, starting at 0. A list filter accepts the name or the number.

The database stores the number too. **Add new values at the end.** If you insert, reorder or remove values, the rows that exist change their meaning: run [`ninjadog evolve`](/Ninjadog/cli#evolve), which writes the `UPDATE` statements.

## entities

The key is the name of the entity, singular and in PascalCase. Ninjadog makes the plural for the routes and tables: `Person` gives `/people`.

### access

Who can use the endpoints of the entity. Without it, a signed-in user sees and changes **only the rows that they created**.

```json
"access": { "read": "public", "write": "admin" }
```

| Value | Who |
|---|---|
| `public` | Anyone, without a token |
| `users` | Any signed-in user, on every row |
| `owner` | A signed-in user, on their own rows. The default of `read` and of `write` |
| `admin` | The `Admin` role |

An admin can always read and change every row. With `"write": "owner"`, any signed-in user can create a row. `write` cannot be wider than `read`.

| For | `read` | `write` |
|---|---|---|
| Personal data: orders, notes, bookings | `owner` | `owner` |
| A public catalogue | `public` | `admin` |
| Reference data for signed-in users | `users` | `admin` |
| Posts that all read, and the author changes | `public` | `owner` |

When every entity is `public` for both, the API has no accounts at all, unless there is an `auth` block. Use this only for a demo or behind a gateway.

### properties

| Property | Meaning |
|---|---|
| `type` | See below |
| `isKey` | `true` on exactly one property |
| `required` | Without it, the property is optional and can be `null` |
| `minLength`, `maxLength` | For `string` |
| `pattern` | A regular expression, for `string` |
| `min`, `max` | For numbers. Decimals are allowed |

| Type | SQLite | PostgreSQL | SQL Server |
|---|---|---|---|
| `string` | `TEXT` | `TEXT` | `NVARCHAR(MAX)`, or `NVARCHAR(450)` for a key |
| `int` | `INTEGER` | `INTEGER` | `INT` |
| `long` | `INTEGER` | `BIGINT` | `BIGINT` |
| `float` | `REAL` | `REAL` | `REAL` |
| `double` | `REAL` | `DOUBLE PRECISION` | `FLOAT` |
| `decimal` | `REAL` | `NUMERIC` | `DECIMAL(18,2)` |
| `bool` | `INTEGER` | `BOOLEAN` | `BIT` |
| `Guid` | `CHAR(36)` | `UUID` | `UNIQUEIDENTIFIER` |
| `DateTime` | `TEXT` | `TIMESTAMPTZ` | `DATETIME2` |
| `DateTimeOffset` | `TEXT` | `TIMESTAMPTZ` | `DATETIMEOFFSET` |
| `DateOnly` | `TEXT` | `DATE` | `DATE` |
| `TimeOnly` | `TEXT` | `TIME` | `TIME` |
| `byte[]` | `BLOB` | `BYTEA` | `VARBINARY(MAX)` |
| an enum | `INTEGER` | `INTEGER` | `INT` |

A `decimal` is a floating-point number in SQLite, and has two decimals in SQL Server. Think about it before you store money.

### Keys

| Key type | Who gives the value |
|---|---|
| `Guid` | The API |
| `int`, `long` | The database |
| `string` | The client, in the `POST` body |

### relationships

In the example, `Author` has many `Book`. Two things are needed:

1. The parent declares the relationship: `relatedEntity` and `relationshipType`.
2. The child declares the foreign key as a property: `AuthorId`, of the same type as the key of `Author`. The name is the parent, then its key:

   | Key of the parent | Foreign key in the child |
   |---|---|
   | `Author.Id` | `AuthorId` |
   | `Category.Name` | `CategoryName` |
   | `Order.OrderId`, which already has the name of the parent | `OrderId` |

   `CategoryId` works too, when there is no `CategoryName`. A property named like the key alone (`Name`) is never a foreign key, and one property cannot be the foreign key of two parents.

| `relationshipType` | What is generated |
|---|---|
| `OneToMany` | A foreign key, and the route `GET /authors/{id}/books` |
| `OneToOne` | A foreign key |
| `ManyToMany`, `OneWay`, `ManyWay` | Nothing, with a warning. For many-to-many, declare the join entity |

### seedData

Rows to insert when the app starts. A row whose key exists is left alone. Give a value for the key and for each required property. A foreign key must point to a seed row of the parent; when an entity refers to itself, the parent row comes first.

The rows are inserted at **every** start. Without `softDelete`, a seeded row that a client deleted comes back at the next start. With `softDelete`, it stays deleted. Remove the row from `seedData` if it must not come back.

The value is a list, as in the example, or the path of a `.csv` file relative to `ninjadog.json`. The first line of the CSV has the property names. An empty cell means no value.
