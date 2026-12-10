# Runtime Acceptance Checks

> **Historical: this checklist predates Plan 00 (Foundation), 2026-11-21. Do not run it as written.**
> It was written for the template's own tables and sample modules: `dbo.user_access`, `dbo.system_menus`,
> the `systemmenu.*` / `useraccess.*` / `useraccesstype.*` permission codes, the Categories and Items
> sample modules (removed in Plan 00, Task 12) and the `db/seed/` scripts (replaced by
> `references/database/`, ADR 0001). Access now reads the `app.*` tables (ADR 0005) and System
> Configuration uses `systemsettings.*`. For the current picture see `docs/modules/access.md`
> (entities, gotchas), `docs/adr/0005-access-control-uses-the-app-schema.md`, the README's "Database
> setup", and `docs/SECURITY-NOTES.md`. The steps below are kept only as the record of what was
> checked against the template.

This file records runtime verification steps that could not be executed in the
implementation environment (no reachable super-application SQL Server, no
issued bearer token) and must be run by a developer with access to a real
environment before the corresponding task is considered fully accepted.

**What this file is.** Every task from Task 8 onward left behind at least one check
that needed a running app talking to a real database and, for anything but the
unauthenticated health probe, a real bearer token — none of which existed in the
environment these tasks were implemented in. Rather than claim those checks passed,
each task recorded exactly what to run and what to expect here, so nothing gets
silently skipped. A section below being unchecked does not mean the corresponding
feature is untested in principle — it means the check is written down and waiting for
someone with a real environment to run it once.

**What you must supply before running anything in this file:**

- A super-application connection string in
  `src/CAS.CoreTrack.Web.Server/appsettings.Development.json`
  (`ConnectionStrings:DefaultConnection`) — see the README's "Configure
  `ConnectionStrings:DefaultConnection`" section. That file is git-ignored; copy
  `appsettings.Development.json.example` beside it if a fresh clone has no such file.
  **Leave `ConnectionStrings:CoreTrack` blank for this checklist** — the
  Development override documented in the README bypasses the encrypted
  `database_connections` lookup, which is exactly the path the tasks below exist to
  verify.
- A `database_connections` row in that super-application database with
  `connection_name = 'CoreTrack'`, `is_active = 1`, and an encrypted connection
  string pointing at the client/tenant application database this template will serve.
- An `application_settings` row named `DbManagerEncryptionKey` in the same
  super-application database — a base64-encoded 32-byte AES key, used to decrypt the
  connection string above. Both of these exist and are read by
  `CurrentApplicationConnectionStringResolver` before the DI container is built; see
  `docs/ARCHITECTURE.md`'s "Startup sequence".
- A bearer token issued by the `Authentication:Authority` configured in
  `src/CAS.CoreTrack.Web.Server/appsettings.json`, for every check below except
  `GET /api/health` (the one `[AllowAnonymous]` endpoint).

**Run the sections in task order** — Task 8, then 9, then 10, 11, 12, 13. Later
sections assume tables and rows earlier sections created (Task 9's `categories` table
before Task 11's `items` checks; `001_template_tables.sql` before
`002_reference_module.sql`; a granted `user_access` row before Task 12's
`verify_token` check), and re-running an earlier section after a later one is not
guaranteed to still make sense against whatever state the later section left behind.

## Task 8

These checks require a reachable super-application database (for
`ConnectionStrings:DefaultConnection`, resolved at startup by
`AddInfrastructure`) and, for any endpoint that isn't `[AllowAnonymous]`, a
valid bearer token issued by the configured `Authentication:Authority`. The
HTTPS port below is taken from
`src/CAS.CoreTrack.Web.Server/Properties/launchSettings.json` (profile
`https`), not the plan's placeholder `7001`.

### Step 7: Verify the API starts and both envelopes are correct

```powershell
dotnet run --project src/CAS.CoreTrack.Web.Server
```

In a second shell:

```powershell
Invoke-RestMethod https://localhost:7013/api/health | ConvertTo-Json
```

Expected — success envelope, and `serverTime` in Philippine time, not UTC:

```json
{ "isSuccess": true, "message": "", "data": { "status": "ok", "serverTime": "2026-09-03T20:15:00" } }
```

```powershell
try { Invoke-RestMethod https://localhost:7013/api/health/boom } catch { $_.ErrorDetails.Message }
```

Expected — the 500 envelope with a trace reference and no stack trace:

```json
{ "isSuccess": false, "message": "An unexpected error occurred. Reference: 0HN..." }
```

Confirm the full exception, with stack trace, appears in the console log and in `logs/log-<date>.txt`.

### Step 8: Verify the EF model against the real databases

```powershell
dotnet ef dbcontext info --project src/CAS.CoreTrack.Infrastructure --startup-project src/CAS.CoreTrack.Web.Server --context CurrentApplicationDbContext
```

Expected: context information printed with no model errors. A failure here means a configuration in Task 5 disagrees with the database.

## Task 9

These checks require the `categories` table to exist in the development
application database and, for every endpoint except the deliberately
unauthenticated probe, a valid bearer token issued by the configured
`Authentication:Authority`. The HTTPS port below is the same real port used
for Task 8, `7013` (from `launchSettings.json`, profile `https`), not the
plan's placeholder `7001`.

### Step 5: Create the table

`db/seed/002_reference_module.sql` is the schema. Run it (after
`db/seed/001_template_tables.sql`, which it depends on) against the development
application database:

```powershell
sqlcmd -S <server> -d <database> -I -i db/seed/001_template_tables.sql
sqlcmd -S <server> -d <database> -I -i db/seed/002_reference_module.sql
```

The `-I` flag turns `QUOTED_IDENTIFIER` ON for the session; `sqlcmd` defaults it OFF, and
`002_reference_module.sql` creates a filtered index (see below), which SQL Server refuses
to create unless `QUOTED_IDENTIFIER` is ON.

The definitions are deliberately **not** repeated here. Two copies of a schema in one
repository drift, and the copy in a checklist is the one nobody updates — read
`db/seed/002_reference_module.sql` for the `categories` columns and for
`UX_categories_name`, which is a **filtered** unique index (`WHERE is_active = 1`) so a
soft-deleted category does not permanently burn its name.

### Step 6: Verify CRUD and the envelopes end to end

```powershell
dotnet run --project src/CAS.CoreTrack.Web.Server
```

In a second shell:

```powershell
$headers = @{ Authorization = "Bearer $env:CAS_TOKEN" }
$base = "https://localhost:7013/api/categories"

# Create
$created = Invoke-RestMethod -Method Post -Uri $base -Headers $headers `
  -ContentType "application/json" -Body '{"name":"Office Supplies","description":"Pens and paper"}'
$created | ConvertTo-Json -Depth 4
```

Expected: `isSuccess: true`, `message: "Category created."`, `data.id` populated,
and **`data.createdAt` set to the current Philippine time** even though no
service code in `CategoryService.CreateAsync` sets `CreatedAt` — the value
must come from `AuditableEntityInterceptor` alone. This is the specific
assertion that proves the audit interceptor works: `CategoryService` never
assigns `CreatedAt`/`CreatedBy`, so a correct timestamp here is only possible
if the interceptor stamped the tracked entity before `SaveChangesAsync`
persisted it.

```powershell
# Conflict
try {
  Invoke-RestMethod -Method Post -Uri $base -Headers $headers `
    -ContentType "application/json" -Body '{"name":"Office Supplies"}'
} catch { $_.Exception.Response.StatusCode; $_.ErrorDetails.Message }
```

Expected: `Conflict` (409) and
`{"isSuccess":false,"message":"A category named 'Office Supplies' already exists."}`.

```powershell
# Not found
try { Invoke-RestMethod -Uri "$base/999999" -Headers $headers }
catch { $_.Exception.Response.StatusCode; $_.ErrorDetails.Message }
```

Expected: `NotFound` (404) and `"Category with id 999999 was not found."`.

```powershell
# Update, dropdown, soft delete
Invoke-RestMethod -Method Put -Uri "$base/$($created.data.id)" -Headers $headers `
  -ContentType "application/json" -Body '{"name":"Office Supplies","description":"Updated","isActive":true}'
Invoke-RestMethod -Uri "$base/dropdown" -Headers $headers | ConvertTo-Json
Invoke-RestMethod -Method Delete -Uri "$base/$($created.data.id)" -Headers $headers
Invoke-RestMethod -Uri "$base/dropdown" -Headers $headers | ConvertTo-Json
```

Expected: the update response's `data.updatedAt` is newer than `data.createdAt`
(again stamped only by the interceptor); the first dropdown call's `data`
array contains an entry for `{"id": <created id>, "name": "Office Supplies"}`;
after the delete call returns `{"isSuccess": true, "message": "Category deactivated."}`,
the second dropdown call's `data` array does **not** contain that category,
while a subsequent `GET /api/categories` still returns the row with
`isActive: false`.

```powershell
# Unauthenticated
try { Invoke-RestMethod -Uri $base } catch { $_.Exception.Response.StatusCode }
```

Expected: `Unauthorized` (401).

## Task 10

These checks require a valid bearer token issued by the configured
`Authentication:Authority`. The HTTPS port below is the same real port used
for Tasks 8 and 9, `7013` (from `launchSettings.json`, profile `https`), not
the plan's placeholder `7001`.

### Step 6: Verify validation and permissions

```powershell
dotnet run --project src/CAS.CoreTrack.Web.Server
```

In a second shell:

```powershell
$headers = @{ Authorization = "Bearer $env:CAS_TOKEN" }
try {
  Invoke-RestMethod -Method Post -Uri "https://localhost:7013/api/categories" -Headers $headers `
    -ContentType "application/json" -Body '{"name":"","description":null}'
} catch { $_.Exception.Response.StatusCode; $_.ErrorDetails.Message }
```

Expected: `BadRequest` (400) with the field-keyed errors object:

```json
{"isSuccess":false,"message":"One or more validation errors occurred.","errors":{"Name":["'Name' must not be empty."]}}
```

#### Step 6a: Assert the claim names the server actually reads

Do this **before** calling the endpoint. `CurrentUser`
(`src/CAS.CoreTrack.Infrastructure/Identity/CurrentUser.cs`) reads exactly three
claim names — `user_id`, `email`, `permissions` — and reads `permissions` with
`FindFirst`, which returns only the **first** claim of that name. A token that spells a
claim differently, omits one, or emits `permissions` as repeated claims instead of one
comma-joined value produces a 403 that looks identical to a correctly-configured token
whose holder simply lacks the permission. That ambiguity is why this step exists: decode
the payload locally and check the literal names, rather than inferring them from a
status code.

```powershell
$payload = $env:CAS_TOKEN.Split('.')[1].Replace('-', '+').Replace('_', '/')
switch ($payload.Length % 4) { 2 { $payload += '==' } 3 { $payload += '=' } }
$claims = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($payload)) | ConvertFrom-Json

# 1. The three literal names must be present, spelled exactly like this.
'user_id', 'email', 'permissions' | ForEach-Object {
  "{0,-12} present={1}" -f $_, ($claims.PSObject.Properties.Name -ccontains $_)
}

# 2. permissions must be ONE comma-separated string, not repeated claims.
$claims.permissions.GetType().Name
$claims.permissions
$claims.user_id
```

Required results — every one of them, not "any of them":

- All three lines from check 1 print `present=True`. A `False` on any line is a **fail**:
  the identity server is issuing a name this server does not read (`userId`, `sub`,
  `permission`, `role`, …), and every downstream check in this file will be
  misleading. Fix the token, not the server.
- Check 2 prints `String`. If it prints `Object[]`, the identity server emitted
  `permissions` as **repeated claims** and `FindFirst` is silently discarding all but the
  first — also a **fail**, and one that leaves most permissions permanently unreadable
  while the first one appears to work.
- The printed `$claims.permissions` value is a single comma-separated list, for example
  `category.view,category.create,item.view`.

Record the printed `user_id` value — Task 12 needs it.

#### Step 6b: A token that HAS `category.view` must return 200

Using a token whose `permissions` value (printed above) contains `category.view`:

```powershell
$headers = @{ Authorization = "Bearer $env:CAS_TOKEN" }
(Invoke-RestMethod -Uri "https://localhost:7013/api/categories" -Headers $headers).isSuccess
```

Required: `True`, from a 200. Anything else is a fail — in particular a 403 here, with
the claim assertions in 6a passing, means `HasPermissionAttribute` is rejecting a
permission the token demonstrably carries.

#### Step 6c: A token that LACKS `category.view` must return 403 with the exact message

Using a second token whose `permissions` value does **not** contain `category.view`:

```powershell
$other = @{ Authorization = "Bearer $env:CAS_TOKEN_NO_CATEGORY_VIEW" }
try { Invoke-RestMethod -Uri "https://localhost:7013/api/categories" -Headers $other }
catch { $_.Exception.Response.StatusCode; $_.ErrorDetails.Message }
```

Required: `Forbidden` (403) and a body whose `message` is exactly
`"Missing permission 'category.view'."`. A 403 carrying any other message means
something other than the permission filter rejected the request.

Both 6b and 6c are required. A single request cannot verify the filter, because a 403
is what both a working filter and a broken claim name produce.

## Task 11

These checks require the `items` table to exist in the development
application database (with `categories` already present from Task 9) and a
valid bearer token issued by the configured `Authentication:Authority`. The
HTTPS port below is the same real port used for Tasks 8-10, `7013` (from
`launchSettings.json`, profile `https`), not the plan's placeholder `7001`.

### Step 6: Create the table

Already done if you ran `db/seed/002_reference_module.sql` in Task 9 — the same script
creates `items`, `IX_items_category_id`, and `FK_items_categories` alongside
`categories`. If you skipped it, run it now (it is idempotent):

```powershell
sqlcmd -S <server> -d <database> -I -i db/seed/002_reference_module.sql
```

As in Task 9, `-I` turns `QUOTED_IDENTIFIER` ON, which the filtered index
`UX_categories_name` requires — `sqlcmd` defaults it OFF and SQL Server refuses to
create the index without it. As in Task 9, the column definitions are not duplicated
here; `db/seed/002_reference_module.sql` is the single copy.

### Step 7: Verify paging, sorting, search, and the FK guard

```powershell
dotnet run --project src/CAS.CoreTrack.Web.Server
```

In a second shell, seed a category and 25 items:

```powershell
$headers = @{ Authorization = "Bearer $env:CAS_TOKEN" }
$cat = (Invoke-RestMethod -Method Post -Uri "https://localhost:7013/api/categories" -Headers $headers `
  -ContentType "application/json" -Body '{"name":"Stationery"}').data

1..25 | ForEach-Object {
  Invoke-RestMethod -Method Post -Uri "https://localhost:7013/api/items" -Headers $headers `
    -ContentType "application/json" `
    -Body (@{ name = "Item $_"; categoryId = $cat.id; unitPrice = $_; quantity = $_; status = 2 } | ConvertTo-Json)
} | Out-Null
```

```powershell
# Paging and sorting
$body = '{"draw":1,"start":0,"length":10,"sortColumn":"UnitPrice","sortDirection":"desc"}'
$page = Invoke-RestMethod -Method Post -Uri "https://localhost:7013/api/items/table" -Headers $headers `
  -ContentType "application/json" -Body $body
$page.data.recordsTotal; $page.data.data.Count; $page.data.data[0].unitPrice; $page.data.data[0].categoryName
```

Expected: `recordsTotal` `25`, exactly `10` rows returned, first row's
`unitPrice` is `25`, and `categoryName` is `"Stationery"` — proving paging,
sorting, and the projection's join all work server-side.

```powershell
# Search - own column
$search = '{"draw":1,"start":0,"length":10,"search":"Item 1"}'
(Invoke-RestMethod -Method Post -Uri "https://localhost:7013/api/items/table" -Headers $headers `
  -ContentType "application/json" -Body $search).data.recordsFiltered
```

Expected: `11` — `Item 1` plus `Item 10` through `Item 19` — and
`recordsTotal` still `25`.

```powershell
# Search - navigation property (Category.Name)
$joined = '{"draw":1,"start":0,"length":10,"search":"Stationery"}'
(Invoke-RestMethod -Method Post -Uri "https://localhost:7013/api/items/table" -Headers $headers `
  -ContentType "application/json" -Body $joined).data.recordsFiltered
```

Expected: `25` — every seeded item belongs to the `Stationery` category, and no item's
own `Name` or `Description` contains that word, so only the `Category.Name` entry in
`ItemService.TableOptions.SearchableColumns` can match. Run this one: `Category.Name` is
the single searchable column that reaches across a join, `CONVENTIONS.md` warns that a
bad `SearchableColumns` entry compiles cleanly and fails only at query-translation time,
and the `"Item 1"` probe above never touches it. A 500 here (rather than `25`) is that
translation failure, and this is the only check in the repository that would catch it.

```powershell
# Sort-column injection is ignored, not executed
$evil = '{"draw":1,"start":0,"length":5,"sortColumn":"Name.Substring(0,1) + \"x\""}'
(Invoke-RestMethod -Method Post -Uri "https://localhost:7013/api/items/table" -Headers $headers `
  -ContentType "application/json" -Body $evil).data.data[0].name
```

Expected: a 200 sorted by `Name` (the default) — **not** a 500, and not an
evaluated expression. This is the specific assertion that proves the
server-owned `SortableColumns` list actually defends the dynamic-LINQ parser:
an unrecognised `sortColumn` must fall back to `DefaultSortColumn` rather than
being passed through to `System.Linq.Dynamic.Core`.

```powershell
# FK guard
try {
  Invoke-RestMethod -Method Post -Uri "https://localhost:7013/api/items" -Headers $headers `
    -ContentType "application/json" -Body '{"name":"Orphan","categoryId":999999,"unitPrice":1,"quantity":1,"status":1}'
} catch { $_.Exception.Response.StatusCode; $_.ErrorDetails.Message }
```

Expected: `Conflict` (409) and
`"Category 999999 does not exist or is inactive."` — not a SQL FK violation
surfacing as a 500.

## Task 12

These checks require a valid bearer token issued by the configured
`Authentication:Authority`, and a `user_access` row in the development
application database linking the token's `user_id` claim to this system. The
HTTPS port below is the same real port used for Tasks 8-11, `7013` (from
`launchSettings.json`, profile `https`), not the plan's placeholder `7001`.

### Step 4: Verify token verification and menu endpoints

```powershell
dotnet run --project src/CAS.CoreTrack.Web.Server
```

In a second shell:

```powershell
$headers = @{ Authorization = "Bearer $env:CAS_TOKEN" }
Invoke-RestMethod -Uri "https://localhost:7013/api/authentication/verify_token" -Headers $headers | ConvertTo-Json -Depth 4
Invoke-RestMethod -Uri "https://localhost:7013/api/authentication/user_menus" -Headers $headers | ConvertTo-Json -Depth 6
Invoke-RestMethod -Uri "https://localhost:7013/api/authentication/user_menu_paths" -Headers $headers | ConvertTo-Json
```

Expected:
- `verify_token` returns `isSuccess: true` with your own `userId`, `fullName`, and `accessType` in the `data` envelope.
- `user_menus` returns `isSuccess: true` with a nested tree structure where child menus appear under `subMenus` and not at the top level.
- `user_menu_paths` returns `isSuccess: true` with a flat, deduplicated list of paths in the `data` array.

`verify_token` has two distinct failure modes that must not be confused with each other.
Run Task 10's Step 6a claim decode first, and use the `user_id` value it printed:

- **`Forbidden` (403), message `"The token does not carry a user_id claim."`** — the
  token has no `user_id` claim under that exact name, or its value is not an integer.
  This is a **token** problem, not a database one; adding `user_access` rows will not
  change it. Go back to Step 6a and get the claim name fixed.
- **`NotFound` (404), message `"User <n> has no active access record in this system."`**
  — the claim was read fine and `<n>` is its value. Before concluding the grant is
  missing, confirm `<n>` is the id you expected:

  ```sql
  SELECT * FROM user_access WHERE user_id = <n> AND is_active = 1;
  ```

  If that returns a row and the endpoint still 404s, the grant exists and something else
  is wrong. If it returns nothing **and** `<n>` matches the user you meant to grant, add
  the row (`db/seed/001_template_tables.sql` has the example `INSERT`, commented out). If
  `<n>` is *not* the id you expected, the identity server is issuing a `user_id` from a
  different population than the one `user_access.user_id` references — that is a
  configuration mismatch to resolve with whoever administers the identity server, not
  something to paper over by seeding a row for whatever `<n>` happens to be.

Either way, do not loosen the check. The system **deliberately** requires an explicit
grant in the database; no user gains access by possessing a valid CAS token alone.

```powershell
# Unauthenticated
try { Invoke-RestMethod -Uri "https://localhost:7013/api/authentication/verify_token" } catch { $_.Exception.Response.StatusCode }
```

Expected: `Unauthorized` (401).

## Task 13

These checks require the same super-application database, client application
database, and bearer token as Tasks 8-12 (see this file's preamble), plus
`db/seed/001_template_tables.sql` and `db/seed/002_reference_module.sql` having been
run against the client application database. The HTTPS port below is the same real
port used for Tasks 8-12, `7013` (from `launchSettings.json`, profile `https`), not the
plan's placeholder `7001`.

### Step 6, item 1: Verify the Swagger surface

```powershell
dotnet run --project src/CAS.CoreTrack.Web.Server
```

In a second shell, or a browser, open `https://localhost:7013/swagger`.

Expected: the endpoint list contains exactly four controllers' worth of operations —
**health** (`GET /api/health`), **categories** (`CategoriesController`'s six actions),
**items** (`ItemsController`'s five actions), and **authentication**
(`AuthenticationController`'s `verify_token`/`user_menus`/`user_menu_paths`) — and
nothing else. In particular, `GET /api/health/boom` must **not** appear: Task 13
removed the `Boom` action from `HealthController` (it existed only to prove the
exception middleware end to end during Task 8; a route that throws on purpose must not
ship).

### Step 6, item 2: Verify `/api/health/boom` now 404s

```powershell
try { Invoke-RestMethod https://localhost:7013/api/health/boom } catch { $_.Exception.Response.StatusCode }
```

Expected: `NotFound` (404) — routing itself rejects the request because the action no
longer exists, which is a different code path from Task 8's check (which hit the
now-deleted action and got a 500 from `ExceptionHandlingMiddleware`). Confirm
`GET /api/health` (no `/boom`) still returns its success envelope unchanged.

### Step 6, item 5: Verify `002_reference_module.sql` is idempotent

Against the client application database:

```sql
DROP TABLE items;
DROP TABLE categories;
```

Then, twice in a row:

```powershell
sqlcmd -S <server> -d <database> -I -i db/seed/002_reference_module.sql
sqlcmd -S <server> -d <database> -I -i db/seed/002_reference_module.sql
```

`-I` turns `QUOTED_IDENTIFIER` ON; without it SQL Server refuses to create the filtered
index `UX_categories_name` (`sqlcmd` defaults the setting OFF).

Expected: both runs succeed with no error. The first run creates `categories`,
`items`, their indexes, and the two `system_menus` rows (`/categories`, `/items`); the
second run's `IF OBJECT_ID(...) IS NULL` / `IF NOT EXISTS (SELECT 1 FROM sys.indexes
WHERE name = ...)` / `IF NOT EXISTS (SELECT 1 FROM system_menus WHERE menu_path = ...)`
guards make every statement a no-op the second time — row counts in `categories`,
`items`, and `system_menus` after the second run must equal the row counts after the
first run.

## Client

Everything above this section runs against the .NET API directly and needed no
browser. These checks are the client's counterpart: they need the real backend, not
MSW, because a mocked run only proves the client's own composition and wiring — it
cannot prove the client agrees with the server's actual contract (response shapes,
status codes, sort/search behaviour). Run the sections above first, so `categories` and
`items` are seeded and a granted `user_access` row exists, then:

```powershell
dotnet run --project src/CAS.CoreTrack.Web.Server
```

In a second shell, from `src/cas.coretrack.web.client`, with `VITE_ENABLE_MOCKS`
**unset** in `.env` (not `true` — a mocked run cannot exercise any of the checks
below):

```powershell
npm run dev
```

Open `http://localhost:5173/` in a browser signed out (no token in `localStorage`) and
confirm each of the following:

- **Sign-in redirects to the identity server.** Loading the app with no valid token
  sends the browser to `VITE_IDENTITY_URL` (`redirectToIdentityServer` in
  `src/app/providers/AuthProvider.tsx`), not to a client-rendered login form — this
  template has none.
- **`verify_token` populates the header.** After a valid token is present
  (`localStorage`'s `accessToken`, set by whatever the identity server redirects back
  with), reload and confirm `Header.tsx` shows the signed-in user's name — proving
  `AuthProvider`'s call to `GET /api/authentication/verify_token` succeeded and
  populated `useAuth().user`, not just that a token exists.
- **The sidebar is built from the server's menus.** `Sidebar.tsx` renders whatever
  `GET /api/authentication/user_menus` returns for this user — confirm the entries
  match what Task 12's runtime check printed for the same token, not a hard-coded
  route list. A user with a different `user_access` grant should see a different menu.
- **Categories CRUD round-trips.** On `/categories`: create a category, confirm it
  appears in the table without a manual refresh (proving `createCrudQueries`'
  invalidation actually fires against the real API, not just against MSW's in-memory
  store); edit it and confirm the change persists across a reload; deactivate it and
  confirm it drops out of the `ItemFormDialog` category dropdown (`getDropDown` — active
  rows only) while still appearing in the Categories table itself (`getAll` — all rows,
  per this file's "list endpoints return every row" rule).
- **The Items table's paging, sorting, and search match the server's counts.** On
  `/items`, seed enough rows to span more than one page (reuse Task 11's seeding
  script), then compare what the UI shows against what Task 11's direct API calls
  returned for the same data: the total row count, the first page's contents, a column
  sort (particularly one server-translated across the `Category.Name` join), and a
  search hit count. A mismatch here means the client's `DataTableRequest` construction
  (`useDataTable`) or its `sortKeyFor` map disagrees with the server's
  `SortableColumns`/`SearchableColumns`, not that the server itself is wrong — Task 11's
  section already confirmed the server side of the same checks.

Confirm the browser console shows no errors and no React warnings while doing all of
the above.

## System Configuration

The `/system-configuration` page administers the three tables that govern navigation and
system access. Its guard rails are the point of the module: each one refuses an operation
that would lock an administrator out or silently restructure the sidebar, and each returns
a 409 whose **message text is the feature** — a guard that fires with the wrong message is
a failed check, not a cosmetic one.

**What you must supply first:** a bearer token carrying the module's permissions
(`systemmenu.view|create|edit|delete`, `useraccess.*`, `useraccesstype.*`). These are
issued by the identity server, not stored in this database — see the README's "Where
permission strings come from". Until they are issued every endpoint here returns 403 and
none of the checks below can run.

**Seeding note.** `db/seed/003_system_configuration_menu.sql` inserts the sidebar row for
the access type named `Administrator`. A database whose access type is named something
else (this template's own dev database uses `admin`) gets **zero rows and no error** — the
filter is a `WHERE`, not a constraint. Check the rowcount rather than trusting a clean
exit. The page is always reachable at `/system-configuration` regardless, so a missing
menu row costs discoverability, not access.

- **The page is reachable and its tabs survive a reload.** Open
  `/system-configuration`. Confirm the sidebar shows a "System Configuration" entry with a
  settings icon (this requires both the seed row's `menu_icon` value and a matching key in
  `Sidebar.tsx`'s `ICONS` map — a mismatch silently renders the generic dashboard icon).
  Switch tabs and confirm the URL gains `?tab=user-access` / `?tab=access-types`, then
  reload and confirm you land on the same tab.
- **Each of the six guards returns 409 with its own message.** Each check must show the
  server's text in the error toast, not a generic failure:
  1. Deactivate the access type your own account holds → "it is the access type of your
     own account".
  2. Delete your own access grant → "it is your own account's access to this system".
  3. Grant access to a user who already has an active grant → "already has an active
     access grant".
  4. Delete a menu that has children → "still has child menus".
  5. Edit a menu and set its parent to itself → "cannot be its own parent".
  6. Delete an access type that still has menus → "still has N menu(s)", naming the count.
- **A parent cycle is refused.** With menu A parented to B, edit B and set its parent to
  A → "would create a cycle in the menu tree". This is the check that a hop-limited walk,
  rather than a single-level comparison, is actually running.
- **"— None —" means no parent.** Edit a top-level menu and confirm the parent picker
  shows "— None —" selected rather than a blank placeholder. Save without touching it,
  then explicitly re-select "— None —" and save again. Both must succeed: the picker's
  sentinel is `0` and the server rejects a literal `parentId` of 0 with "Parent menu 0
  does not exist.", so this check proves the client still normalises it back to null.
- **Deleting a menu is permanent; deleting a grant or a type is not.** `system_menus` has
  no `is_active` column, so its delete is a hard `DELETE` — confirm a deleted menu is gone
  from the table and from the sidebar after a reload. By contrast, a deactivated access
  grant or access type stays in its own table with an "Inactive" badge and merely drops
  out of pickers.
- **The module can hide itself, by design.** Deleting the System Configuration menu row
  removes it from the sidebar. This is accepted, not guarded: the route stays reachable by
  typing `/system-configuration`, and special-casing one `menu_path` would break the
  moment `init-project.mjs` rewrites the base path. Confirm the page still loads by URL
  after deleting its own menu row, then re-seed the row.

Confirm the browser console shows no errors and no React warnings while doing all of the
above.

## ISS-001 — Team Roster pickers (ADR 0011)

Run by Ralph on 2026-12-10 against dev (.4, `cas.coretrack`), branch `fix/iss-001-roster-pickers` at
5c48080: API (`dotnet run --project src/CAS.CoreTrack.Web.Server --launch-profile https`) and client
(`npm run dev`), both from the branch. Roles switched as ISS-003 describes. **Result: every check
below behaved as expected.**

Before running it again in a fresh worktree, copy the three git-ignored files from the main checkout:
`src/CAS.CoreTrack.Web.Server/appsettings.Development.json`, `src/cas.coretrack.web.client/.env` (without
it every page redirects to sign-in) and `src/cas.coretrack.web.client/.env.development.local`.

**Scorecard → Data Entry**

- [x] Team Lead with one roster team: Department and Business Unit are selected already; Employee lists
  only that team's roster members.
- [x] Department Lead: their department is selected; Business Unit is selected only when the department
  has one team.
- [x] Admin: nothing is selected; Business Unit waits for Department, Employee waits for Business Unit.
- [x] Changing Department clears Business Unit and Employee; changing Business Unit clears Employee.
- [x] Submitting with no Business Unit shows "Business Unit is required."; picking one clears it at once.
- [x] `dropdowns/employees` is only called with both `departmentId` and `businessUnitId`; no 400s.
- [x] A saved scorecard's detail shows the roster team name as Business Unit.
- [x] The dashboard Business Unit filter lists roster teams and filters by them.

**The other entry forms (Team Lead, plus one Admin submit each)**

- [x] Performance Evaluation: as Scorecard; the template loads after the employee is picked.
- [x] Coaching: as Scorecard; the checklist loads.
- [x] PIP: as Scorecard; the message reads "Business Unit is required" (PIP's style, no period).
- [x] OVR: as Scorecard; picking an employee fills Position only, never Department; an empty Department
  or Business Unit shows "Department is required" / "Business Unit is required".
- [x] OVR: the Team Lead picker is unchanged and a report saves.
- [x] Home → Violations tile: the team hints are roster team names.

Expected and not a defect: the active employees with no roster row (20 on .4 at the Phase 0 count)
appear in no Employee picker, and a record about one is refused with 409 (BR-ACC-010).
