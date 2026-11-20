# CAS.CoreTrack.Web

Reusable .NET 9 clean-architecture system template. Future CAS projects are generated
from this skeleton.

## Solution structure

```
CAS.CoreTrack.Web.sln
src/
  CAS.CoreTrack.Domain/          class library, net9.0
  CAS.CoreTrack.Application/     class library, net9.0
  CAS.CoreTrack.Infrastructure/  class library, net9.0
  CAS.CoreTrack.Web.Server/      ASP.NET Core Web API, net9.0
db/
  000_create_database.sql             creates the tenant database, run against master
  bootstrap.ps1                       creates the database + applies every seed, in order
  seed/                               idempotent SQL, see "Database setup" below
docs/
  ADDING-A-MODULE.md                  walkthrough for scaffolding a new module
  ARCHITECTURE.md                     reference graph, startup sequence, request lifecycle
  CONVENTIONS.md                      the rules every module in this template follows
  RUNTIME-ACCEPTANCE.md               manual verification checklist for a real environment
  SECURITY-NOTES.md                   known, unfixed findings — read before going to production
tools/
  init-project.mjs, generate-module.mjs, remove-module.mjs, verify-templates.mjs
  templates/                          source of truth for a generated module's shape
```

## Reference graph

```
Web.Server  -->  Application
Web.Server  -->  Infrastructure
Infrastructure  -->  Application
Infrastructure  -->  Domain
Application  -->  Domain
Domain  -->  (nothing)
```

`Domain` has zero project references and zero package references — this is enforced,
not incidental. `Application` never references Entity Framework. See
`docs/ARCHITECTURE.md` for what each project may and may not do, and why.

## Creating a new system from this template

This repository is the template, not a project — turn it into one, once, from the
repository root:

```powershell
node tools/init-project.mjs CAS.Payroll.Web
```

This rewrites every occurrence of the template's own identity (`CAS.CoreTrack`,
the client's npm package name, `cas.coretrack.web.client`, the
`/cas/coretrack/` base path, the `CoreTrack` database name) to the
equivalents derived from the name you gave it,
renames the four backend project folders/`.csproj` files, the client folder, and the
`.sln` file, then **deletes `docs/superpowers/` and itself** (`tools/init-project.mjs`)
— there is no "run it twice" or "undo" beyond `git checkout .` immediately after.

**"CORE AGILE SYSTEM" is not rewritten.** It is the product brand shown in the
sidebar, the browser title, the footer and the Swagger title, and every system built
from this template keeps it. Only the project's own identity — namespaces, folders,
package name, base path, database name — changes. To use a different brand, change
the literal in `index.html`, `Sidebar.tsx`, `Footer.tsx` and
`ServiceCollectionExtensions.cs`.

It refuses to run on anything but a clean working tree, and only once — it looks for
`CAS.CoreTrack.Web.sln` and stops if that file is already gone. Commit or stash
first: an interruption during the content-rewrite phase is recovered with
`git checkout .`, but an interruption during the rename phase also leaves orphaned
(untracked) renamed copies behind, recovered with `git checkout . && git clean -fd`.

It does **not** touch `launchSettings.json` ports — two projects on one machine need
different ports and the script cannot know which are free. Change them yourself if
they collide with something else running locally.

## Tooling

Four scripts under `tools/`, all run with `node`:

- **`tools/init-project.mjs <Company.Product.Web>`** — one-time instantiation described
  above. Destructive and self-deleting; do not run it a second time or against a dirty
  tree.
- **`tools/generate-module.mjs <Entity> [--plural=X] [--table]`** — scaffolds a new
  CRUD module across all four backend layers and the client, plus one SQL script. Also
  `npm run create:module` from the client directory.
- **`tools/remove-module.mjs <Entity> [--plural=X] [--force]`** — the inverse of the
  above; leaves the generated seed SQL in place. Also `npm run delete:module`.
- **`tools/verify-templates.mjs`** — the anti-drift check: generates a probe module in
  both shapes, builds and type-checks with it present, asserts template conventions,
  then removes it and confirms a clean tree. Also `npm run verify:templates`.

See `docs/ADDING-A-MODULE.md` for the full module-authoring walkthrough — the one
command, what the 14 generated files are, what the generator does not do, and how to
add a field beyond the generated `Name`/`Description`/`IsActive`.

## Prerequisites

- .NET 9 SDK.
- The EF Core CLI, which `docs/RUNTIME-ACCEPTANCE.md` uses (`dotnet ef dbcontext info`)
  and which design-time migrations need:

  ```powershell
  dotnet tool install --global dotnet-ef
  ```
- A **super-application** SQL Server database, reachable from this machine, that
  already has:
  - a `database_connections` row with `connection_name = 'CoreTrack'` and an
    active, AES-encrypted connection string for this project's own (client/tenant)
    application database, and
  - an `application_settings` row named `DbManagerEncryptionKey`, a base64-encoded
    32-byte AES key, used to decrypt it.

  This template does not create or manage the super-application database — that is
  shared infrastructure this project connects to, and it is a hard requirement: there
  is no fallback connection string, no dev auth bypass, and no in-memory provider. If
  either row is missing, the app will not start. See "Startup sequence" in
  `docs/ARCHITECTURE.md` for exactly what happens and why.
- The client/tenant application database itself (whatever `CoreTrack` decrypts
  to), reachable from this machine, where `db/seed/` will be run.
- A bearer token issued by the configured `Authentication:Authority`
  (`src/CAS.CoreTrack.Web.Server/appsettings.json`) for any endpoint that is not
  `[AllowAnonymous]` — every endpoint except `GET /api/health`.

## Configure `ConnectionStrings:DefaultConnection`

`ConnectionStrings:DefaultConnection` is the **only** plaintext secret this template
needs in configuration — it is the super-application connection string described
above, not the client application's own connection string (that one is resolved for
you at startup, decrypted from `database_connections`).

Set it in `src/CAS.CoreTrack.Web.Server/appsettings.Development.json` for local
development, or via user secrets / an environment variable
(`ConnectionStrings__DefaultConnection`) for anything closer to production:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=...;Database=...;User Id=...;Password=...;TrustServerCertificate=True"
  }
}
```

`appsettings.Development.json` is **git-ignored** — it is the per-developer file that
holds real credentials, so it is deliberately not in source control. A fresh clone will
not have it; copy the template that ships beside it:

```powershell
copy src\CAS.CoreTrack.Web.Server\appsettings.Development.json.example `
     src\CAS.CoreTrack.Web.Server\appsettings.Development.json
```

## Development-only `CoreTrack` override

Normally the client/tenant connection string is resolved for you at startup, decrypted
from the super-application's `database_connections` table. For local development you can
skip that entirely: set `ConnectionStrings:CoreTrack` in
`appsettings.Development.json` and, **when `ASPNETCORE_ENVIRONMENT=Development`**, that
value is used verbatim — no `database_connections` row and no `DbManagerEncryptionKey`
setting are needed.

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=...;Database=<super_application_db>;...",
    "CoreTrack": "Server=...;Database=<tenant_db>;..."
  }
}
```

Leave it blank or omit it to use the normal encrypted lookup. The key is **inert outside
Development** — in any other environment it is ignored even if present, and the encrypted
lookup is the only path. `DefaultConnection` remains required in every environment
regardless, because `SuperApplicationDbContext` is registered against it either way.
See "Startup sequence" in `docs/ARCHITECTURE.md` for the exact ordering.

## Configure `Cors:AllowedOrigins`

Outside Development, CORS accepts exactly the origins listed in the `Cors:AllowedOrigins`
array (`src/CAS.CoreTrack.Web.Server/appsettings.json`, shipped empty). **A deployed
project must populate it** with the full origins of the sites that call this API:

```json
{
  "Cors": {
    "AllowedOrigins": [ "https://app.example.com", "https://admin.example.com" ]
  }
}
```

An empty or absent array allows no cross-origin caller at all — deliberately, so a
project that forgets this setting fails visibly in the browser rather than silently
shipping a permissive policy. In Development only, any `http(s)://localhost:<port>`
origin is accepted, which is what lets the SPA dev server talk to the API without
configuration.

## Where permission strings come from

`[HasPermission("systemsettings.view")]` checks the `permissions` claim of the CAS bearer
token — a single comma-separated string, read in
`src/CAS.CoreTrack.Infrastructure/Identity/CurrentUser.cs`. **Permission strings are
issued by the identity server** (`Authentication:Authority`); they are not stored in this
project's database and there is nothing to seed.

`user_access` and `system_menus` are a different mechanism and govern the **sidebar and
system access** only: `user_access` says whether a user may reach this system at all
(`verify_token` 404s without a row), and `system_menus` says which menu entries their
access type sees. Neither table has a permission column, and **granting a `user_access`
row grants no API permission whatsoever** — a user with a `user_access` row but no
`systemsettings.create` still gets 403 from `POST /api/system-menus`.

So the path from "valid CAS token" to "token containing `systemsettings.create`" does not run
through this repository: ask whoever administers the identity server to have the
permission issued for the relevant role, then re-issue the token. Until they do, the
endpoint 403s no matter what this database contains.

## Database setup

Everything below targets the **client/tenant application database** (the one
`CoreTrack` resolves to — not the super-application database).

### Quick start

`db/bootstrap.ps1` creates the database and applies every seed script in order:

```powershell
.\db\bootstrap.ps1 -Server <server> -Database <database>
```

It is idempotent, so re-running it is also how you apply newly added seed scripts to an
existing database. Pass `-SeedOnly` to skip creation and apply the seeds alone:

```powershell
.\db\bootstrap.ps1 -Server <server> -Database <database> -SeedOnly
```

The runner discovers `db/seed/*.sql` by globbing and sorts by filename, so a newly added
script is picked up automatically — the numeric prefix *is* the dependency order. It runs
`sqlcmd` with `-b`, so a failing script stops the run instead of letting the next one
execute against a half-built database.

### Manual sequence

The equivalent by hand. `db/000_create_database.sql` runs against **`master`**, because
the database it creates does not exist yet; the seeds run against that new database:

```powershell
sqlcmd -S <server> -d master -I -v DbName="<database>" -i db/000_create_database.sql
sqlcmd -S <server> -d <database> -I -i db/seed/001_template_tables.sql
sqlcmd -S <server> -d <database> -I -i db/seed/002_reference_module.sql
sqlcmd -S <server> -d <database> -I -i db/seed/003_system_configuration_menu.sql
sqlcmd -S <server> -d <database> -I -i db/seed/004_permissions.sql
```

The `-I` flag turns `QUOTED_IDENTIFIER` ON for the session; `sqlcmd` defaults it OFF, and
`002_reference_module.sql` creates `UX_categories_name` as a **filtered** index (`WHERE
is_active = 1`), which SQL Server refuses to create unless `QUOTED_IDENTIFIER` is ON.

Every script is idempotent — `CREATE DATABASE` is guarded by a `DB_ID(...) IS NULL`
check, every `CREATE TABLE` by `IF OBJECT_ID(...) IS NULL`, every index by a
`sys.indexes` check, and every insert by an existence check — so re-running any of them
against a database that already has these tables is safe and a no-op.

`000_create_database.sql` creates the empty database and sets `READ_COMMITTED_SNAPSHOT`
ON so readers do not block on writers. `DbName` has no default: without `-v DbName`,
`sqlcmd` aborts rather than create a database under a guessed name. This script creates
the **client/tenant** database only — the super-application database that holds
`database_connections` remains outside this template's scope, as described above.

`001_template_tables.sql` creates the spine tables (`user_access_types`,
`user_access`, `system_menus`, `system_settings`, `audit_logs`) and seeds the
`Administrator`/`User` access types. It leaves the example grant that links a real user
to `Administrator` **commented out** — it needs a real `login_credentials.id` that only
the deploying developer knows, so uncomment and edit that `INSERT` yourself once you
know which user should have access; see `docs/RUNTIME-ACCEPTANCE.md`'s Task 12 section
for what happens if you skip this.

`002_reference_module.sql` creates the reference module tables (`categories`, `items`)
and their menu rows, and depends on `001_template_tables.sql` having already run
(it reads `user_access_types` and writes to `system_menus`).

## Run

```powershell
dotnet build CAS.CoreTrack.Web.sln
dotnet run --project src/CAS.CoreTrack.Web.Server
```

The HTTPS port is whatever `src/CAS.CoreTrack.Web.Server/Properties/launchSettings.json`
assigns to the `https` profile (`7013` at the time of writing — check that file, it is
the source of truth). In Development, Swagger is served at
`https://localhost:<port>/swagger`.

## Before writing a new module

Read `docs/CONVENTIONS.md` first. It states, with the reason for each, the rules every
module in this template follows — no `try`/`catch` in controllers, services return
`ApiResponse`/`ApiResponse<T>`, `Application` never references Entity Framework, timestamps
and audit fields come from `IDateTimeProvider`/the audit interceptor and not from a
service, new entities use `unitOfWork.Repository<T>()` rather than a per-entity
repository class, DataTable sortable/searchable columns are server-owned, permission
strings follow `<module>.<action>`, and table/column names are snake_case set only in
`IEntityTypeConfiguration<T>`. The System Configuration slice (`Features/SystemMenus/`, `Features/UserAccesses/` and
`Features/UserAccessTypes/`, with `SystemMenusController`, `UserAccessController` and
`UserAccessTypesController`) is the
reference implementation of every one of these rules — copy their shape, not just
their intent.

Then read `docs/ADDING-A-MODULE.md` for the actual walkthrough: run
`node tools/generate-module.mjs <Entity>` rather than copying the System Configuration slice by
hand — the generator produces exactly the shape these conventions describe, and
`npm run verify:templates` is what keeps it that way.

## First-run verification

`docs/RUNTIME-ACCEPTANCE.md` is the checklist for verifying this template actually
works end to end against a real super-application database, a real client database, and
a real bearer token — none of which existed in the environment this template was built
in. Read its preamble for what you need to supply, then work through it in task order
before trusting a fresh clone of this template in a new environment.
