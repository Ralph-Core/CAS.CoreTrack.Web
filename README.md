# CAS.SystemTemplate.Web

Reusable .NET 9 clean-architecture system template. Future CAS projects are generated
from this skeleton.

## Solution structure

```
CAS.SystemTemplate.Web.sln
src/
  CAS.SystemTemplate.Domain/          class library, net9.0
  CAS.SystemTemplate.Application/     class library, net9.0
  CAS.SystemTemplate.Infrastructure/  class library, net9.0
  CAS.SystemTemplate.Web.Server/      ASP.NET Core Web API, net9.0
db/
  seed/                               idempotent SQL, see "Database setup" below
docs/
  ARCHITECTURE.md                     reference graph, startup sequence, request lifecycle
  CONVENTIONS.md                      the rules every module in this template follows
  RUNTIME-ACCEPTANCE.md               manual verification checklist for a real environment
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

## Prerequisites

- .NET 9 SDK.
- The EF Core CLI, which `docs/RUNTIME-ACCEPTANCE.md` uses (`dotnet ef dbcontext info`)
  and which design-time migrations need:

  ```powershell
  dotnet tool install --global dotnet-ef
  ```
- A **super-application** SQL Server database, reachable from this machine, that
  already has:
  - a `database_connections` row with `connection_name = 'System_Template'` and an
    active, AES-encrypted connection string for this project's own (client/tenant)
    application database, and
  - an `application_settings` row named `DbManagerEncryptionKey`, a base64-encoded
    32-byte AES key, used to decrypt it.

  This template does not create or manage the super-application database — that is
  shared infrastructure this project connects to, and it is a hard requirement: there
  is no fallback connection string, no dev auth bypass, and no in-memory provider. If
  either row is missing, the app will not start. See "Startup sequence" in
  `docs/ARCHITECTURE.md` for exactly what happens and why.
- The client/tenant application database itself (whatever `System_Template` decrypts
  to), reachable from this machine, where `db/seed/` will be run.
- A bearer token issued by the configured `Authentication:Authority`
  (`src/CAS.SystemTemplate.Web.Server/appsettings.json`) for any endpoint that is not
  `[AllowAnonymous]` — every endpoint except `GET /api/health`.

## Configure `ConnectionStrings:DefaultConnection`

`ConnectionStrings:DefaultConnection` is the **only** plaintext secret this template
needs in configuration — it is the super-application connection string described
above, not the client application's own connection string (that one is resolved for
you at startup, decrypted from `database_connections`).

Set it in `src/CAS.SystemTemplate.Web.Server/appsettings.Development.json` for local
development (that file is a per-developer override and is not meant to hold real
secrets in source control long-term), or via user secrets / an environment variable
(`ConnectionStrings__DefaultConnection`) for anything closer to production:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=...;Database=...;User Id=...;Password=...;TrustServerCertificate=True"
  }
}
```

## Configure `Cors:AllowedOrigins`

Outside Development, CORS accepts exactly the origins listed in the `Cors:AllowedOrigins`
array (`src/CAS.SystemTemplate.Web.Server/appsettings.json`, shipped empty). **A deployed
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

`[HasPermission("category.view")]` checks the `permissions` claim of the CAS bearer
token — a single comma-separated string, read in
`src/CAS.SystemTemplate.Infrastructure/Identity/CurrentUser.cs`. **Permission strings are
issued by the identity server** (`Authentication:Authority`); they are not stored in this
project's database and there is nothing to seed.

`user_access` and `system_menus` are a different mechanism and govern the **sidebar and
system access** only: `user_access` says whether a user may reach this system at all
(`verify_token` 404s without a row), and `system_menus` says which menu entries their
access type sees. Neither table has a permission column, and **granting a `user_access`
row grants no API permission whatsoever** — a user with a `user_access` row but no
`item.create` in their token still gets 403 from `POST /api/items`.

So the path from "valid CAS token" to "token containing `item.create`" does not run
through this repository: ask whoever administers the identity server to have the
permission issued for the relevant role, then re-issue the token. Until they do, the
endpoint 403s no matter what this database contains.

## Database setup

Run both scripts, in order, against the **client/tenant application database** (the
one `System_Template` resolves to — not the super-application database):

```powershell
sqlcmd -S <server> -d <database> -i db/seed/001_template_tables.sql
sqlcmd -S <server> -d <database> -i db/seed/002_reference_module.sql
```

Both scripts are idempotent — every `CREATE TABLE` is guarded by
`IF OBJECT_ID(...) IS NULL`, every index by a `sys.indexes` check, and every insert by
an existence check — so re-running either one against a database that already has
these tables is safe and a no-op.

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
dotnet build CAS.SystemTemplate.Web.sln
dotnet run --project src/CAS.SystemTemplate.Web.Server
```

The HTTPS port is whatever `src/CAS.SystemTemplate.Web.Server/Properties/launchSettings.json`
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
`IEntityTypeConfiguration<T>`. `Features/Categories/` and `Features/Items/` are the
reference implementations of every one of these rules — copy their shape, not just
their intent.

## First-run verification

`docs/RUNTIME-ACCEPTANCE.md` is the checklist for verifying this template actually
works end to end against a real super-application database, a real client database, and
a real bearer token — none of which existed in the environment this template was built
in. Read its preamble for what you need to supply, then work through it in task order
before trusting a fresh clone of this template in a new environment.
