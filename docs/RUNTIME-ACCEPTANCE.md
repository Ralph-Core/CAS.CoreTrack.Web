# Runtime Acceptance Checks

This file records runtime verification steps that could not be executed in the
implementation environment (no reachable super-application SQL Server, no
issued bearer token) and must be run by a developer with access to a real
environment before the corresponding task is considered fully accepted.

## Task 8

These checks require a reachable super-application database (for
`ConnectionStrings:DefaultConnection`, resolved at startup by
`AddInfrastructure`) and, for any endpoint that isn't `[AllowAnonymous]`, a
valid bearer token issued by the configured `Authentication:Authority`. The
HTTPS port below is taken from
`src/CAS.SystemTemplate.Web.Server/Properties/launchSettings.json` (profile
`https`), not the plan's placeholder `7001`.

### Step 7: Verify the API starts and both envelopes are correct

```powershell
dotnet run --project src/CAS.SystemTemplate.Web.Server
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
dotnet ef dbcontext info --project src/CAS.SystemTemplate.Infrastructure --startup-project src/CAS.SystemTemplate.Web.Server --context CurrentApplicationDbContext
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

Run against the development application database:

```sql
CREATE TABLE categories (
    id           INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_categories PRIMARY KEY,
    name         NVARCHAR(150)  NOT NULL,
    description  NVARCHAR(500)  NULL,
    is_active    BIT            NOT NULL CONSTRAINT DF_categories_is_active DEFAULT (1),
    created_at   DATETIME       NOT NULL,
    created_by   NVARCHAR(50)   NULL,
    updated_at   DATETIME       NULL,
    updated_by   NVARCHAR(50)   NULL
);
CREATE UNIQUE INDEX UX_categories_name ON categories (name);
```

### Step 6: Verify CRUD and the envelopes end to end

```powershell
dotnet run --project src/CAS.SystemTemplate.Web.Server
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
dotnet run --project src/CAS.SystemTemplate.Web.Server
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

```powershell
Invoke-RestMethod -Uri "https://localhost:7013/api/categories" -Headers $headers
```

Expected: if the token's `permissions` claim contains `category.view`, a 200
envelope. If it does not, `Forbidden` (403) with
`"Missing permission 'category.view'."` — **either result verifies the
filter**; decode the token at jwt.io to see which one to expect before
running the request.

## Task 11

These checks require the `items` table to exist in the development
application database (with `categories` already present from Task 9) and a
valid bearer token issued by the configured `Authentication:Authority`. The
HTTPS port below is the same real port used for Tasks 8-10, `7013` (from
`launchSettings.json`, profile `https`), not the plan's placeholder `7001`.

### Step 6: Create the table

Run against the development application database:

```sql
CREATE TABLE items (
    id           INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_items PRIMARY KEY,
    name         NVARCHAR(200)  NOT NULL,
    description  NVARCHAR(1000) NULL,
    category_id  INT            NOT NULL,
    unit_price   DECIMAL(18,2)  NOT NULL CONSTRAINT DF_items_unit_price DEFAULT (0),
    quantity     INT            NOT NULL CONSTRAINT DF_items_quantity DEFAULT (0),
    status       INT            NOT NULL CONSTRAINT DF_items_status DEFAULT (1),
    is_active    BIT            NOT NULL CONSTRAINT DF_items_is_active DEFAULT (1),
    created_at   DATETIME       NOT NULL,
    created_by   NVARCHAR(50)   NULL,
    updated_at   DATETIME       NULL,
    updated_by   NVARCHAR(50)   NULL,
    CONSTRAINT FK_items_categories FOREIGN KEY (category_id) REFERENCES categories (id)
);
CREATE INDEX IX_items_category_id ON items (category_id);
```

### Step 7: Verify paging, sorting, search, and the FK guard

```powershell
dotnet run --project src/CAS.SystemTemplate.Web.Server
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
# Search
$search = '{"draw":1,"start":0,"length":10,"search":"Item 1"}'
(Invoke-RestMethod -Method Post -Uri "https://localhost:7013/api/items/table" -Headers $headers `
  -ContentType "application/json" -Body $search).data.recordsFiltered
```

Expected: `11` — `Item 1` plus `Item 10` through `Item 19` — and
`recordsTotal` still `25`.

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
dotnet run --project src/CAS.SystemTemplate.Web.Server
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

If `verify_token` returns `NotFound` (404), your user has no row in `user_access` for this database — add one (Task 13's seed script includes an example) rather than loosening the check. The system **deliberately** requires an explicit grant in the database; no user gains access by possessing a valid CAS token alone.

```powershell
# Unauthenticated
try { Invoke-RestMethod -Uri "https://localhost:7013/api/authentication/verify_token" } catch { $_.Exception.Response.StatusCode }
```

Expected: `Unauthorized` (401).
