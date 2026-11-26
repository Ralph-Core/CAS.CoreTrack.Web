# Adding a module

This is the walkthrough for adding a feature to a project built from this template —
a new database table with a full CRUD screen behind it. Read `docs/CONVENTIONS.md`
first if you have not: this generator produces code that follows those rules, and
the rest of this document assumes you know why they exist.

> **CoreTrack:** the generator was adapted to CoreTrack's database (ADRs 0001–0004).
> Where this walkthrough still says `db/seed/NNN_*.sql`, snake_case, `IsActive`
> soft delete, or permissions in `db/seed/004_permissions.sql`, read it as follows:
>
> - `--schema=<schema>` is **required**: the module's schema (`app`, `scr`, `pev`,
>   `cch`, `pip`, `ovr`, `sfr3`, `pol`, `fmg`, `evr`, or a new one). Never `dbo`.
> - The table is `<schema>.<Entities>` with PascalCase columns and an `<Entity>Id`
>   key; the entity's properties carry the column names and implement
>   `IAuditableRecord` (INT `CreatedBy`/`UpdatedBy`).
> - `--table-name=<Table>` and `--key=<KeyColumn>` override the table and key when
>   they differ from the defaults. Use them when the class name has to be unique
>   across schemas, e.g. `PipSignature` → `pip.Signatures` / `SignatureId`.
> - Availability is `IsDeleted` (ADR 0002). Services return available rows only,
>   delete sets `IsDeleted = 1`, and uniqueness is scoped to available rows.
> - The SQL draft goes to `references/database/Sql/Generated/<schema>.<Entities>.sql`.
>   It creates the table and seeds the four permission codes, the ADMIN grant and
>   the menu into the `app.*` tables. Fold it into the module's `Sql/<Module>_Schema.sql`
>   before it is run.
> - Permission codes are all lowercase (`purchaseorder.view`), like the
>   `app.Permissions` catalog.

## The one command

```powershell
node tools/generate-module.mjs Invoice --schema=fin
```

`<Entity>` is PascalCase, singular, no spaces or punctuation (`Invoice`, not
`invoice` or `Sales Invoice`). This writes 14 files across all four backend layers
and the client, patches the two client router files, and emits one SQL script. Also
available from the client directory as `npm run create:module -- Invoice` (it forwards
its arguments to the same script — note the `--` before the entity name).

Two flags:

- **`--plural=<Plural>`** — for an irregular plural the built-in pluraliser gets
  wrong, or where the plural equals the singular and the generator would otherwise
  refuse (an "uncountable" name like `Equipment`). `pluralize()`
  (`tools/lib/naming.mjs`) only handles `-y` → `-ies`, sibilant → `-es`, and the
  default `-s` — anything else needs the override:

  ```powershell
  node tools/generate-module.mjs Person --schema=app --plural=People
  ```

- **`--table`** — see "Which shape: default or `--table`" below.

  ```powershell
  node tools/generate-module.mjs Shipment --schema=ops --table
  ```

- **`--table-name=<Table>` / `--key=<KeyColumn>`** (CoreTrack): when the table or
  its key isn't `<Entities>` / `<Entity>Id`:

  ```powershell
  node tools/generate-module.mjs PipSignature --schema=pip --table-name=Signatures --key=SignatureId
  ```

### Naming: PascalCase in, camelCase route, PascalCase table in its schema

A multi-word entity name is derived consistently but **not identically** across
layers. For `PurchaseOrder`:

| What | Value |
| --- | --- |
| C# class / files | `PurchaseOrder`, `PurchaseOrderService`, … |
| Client feature folder | `src/features/purchaseOrders/` (camelCase) |
| Route | `/purchaseOrders` (camelCase) |
| Permission prefix | `purchaseorder.*` (all lowercase, like the `app.Permissions` catalog) |
| SQL table name | `<schema>.PurchaseOrders` (PascalCase, set in `PurchaseOrderConfiguration.cs`; `--table-name` overrides) |
| Key column / property | `PurchaseOrderId` (`--key` overrides) |
| Generated SQL draft | `references/database/Sql/Generated/<schema>.PurchaseOrders.sql` |

## What the 14 files are

Backend, one file per layer plus a controller:

| File | Layer |
| --- | --- |
| `src/CAS.CoreTrack.Domain/Entities/CurrentApplication/Tables/<Entity>.cs` | Domain — the entity |
| `src/CAS.CoreTrack.Infrastructure/Persistence/Configurations/CurrentApplication/Tables/<Entity>Configuration.cs` | Infrastructure — `IEntityTypeConfiguration<T>`, table/column names, the filtered unique index |
| `src/CAS.CoreTrack.Application/Features/<Entities>/<Entity>Dtos.cs` | Application — `<Entity>Dto`, `Create<Entity>Request`, `Update<Entity>Request` |
| `src/CAS.CoreTrack.Application/Features/<Entities>/<Entity>Validators.cs` | Application — FluentValidation for the two requests |
| `src/CAS.CoreTrack.Application/Features/<Entities>/I<Entity>Service.cs` | Application — the service interface |
| `src/CAS.CoreTrack.Application/Features/<Entities>/<Entity>Service.cs` | Application — the service implementation |
| `src/CAS.CoreTrack.Web.Server/Controllers/<Entities>Controller.cs` | Web.Server — the controller, one `[HasPermission]` per action |

Client, all under `src/features/<entities>/` (camelCase folder):

| File | Purpose |
| --- | --- |
| `types.ts` | DTO and request shapes, hand-written to match the server |
| `api.ts` | one line: `createCrudApi<TDto, TCreate, TUpdate>("<entities>")` |
| `queries.ts` | one line: `createCrudQueries("<entities>", api)` — typed TanStack Query hooks with cache invalidation wired |
| `schema.ts` | `yup` schema mirroring the server's FluentValidation rules |
| `components/columns.tsx` | the table's `ColumnDef` list, including the Active/Inactive badge |
| `components/<Entity>FormDialog.tsx` | the create/edit dialog |
| `pages/<Entities>Page.tsx` | composes `PageHeader` + `DataTable` + the form dialog + `ConfirmDialog`, kept to 100 lines or fewer |

Plus one SQL script, **not** one of the 14: `db/seed/NNN_<entities>.sql`, numbered
one past the highest existing `db/seed/NNN_*.sql` file.

The generator also patches two files it does not create: it adds a `ROUTES` entry
to `src/app/routes/routes.config.tsx` and a permission-guarded route to
`src/app/routes/router.tsx`.

## Which shape: default or `--table`

The default shape fetches the whole list once (`GetAllAsync`) and filters it in the
browser — the System Configuration tables are the closest hand-built reference. Reach for `--table` when the list needs
server-side paging, sorting, or search instead — what `SystemMenuService` does: the service
exposes `GetTableAsync(DataTableRequest)`, backed by a `DataTableOptions` with
`SortableColumns`/`SearchableColumns`, and the client page uses `useDataTable` with
a `sortKeyFor` map. Choose `--table` when you expect enough rows that shipping the
full list to the browser stops being reasonable, or when you already know the list
needs a search box; choose the default otherwise — it's less code and no less
correct for a short list.

Both shapes write the same 14 file paths, just from different templates
(`tools/templates/backend` / `tools/templates/client` vs.
`tools/templates/backend-table` / `tools/templates/client-table`); `remove-module.mjs`
does not need to know which shape you generated.

### `SearchableColumns` may name string columns only

If you generated with `--table`, look at the `TableOptions` in
`<Entity>Service.cs`:

```csharp
private static readonly DataTableOptions TableOptions = new()
{
	DefaultSortColumn = "Name",
	SortableColumns = ["Name", "IsActive", "CreatedAt"],
	SearchableColumns = ["Name", "Description"]
};
```

`SortableColumns` can name any column — `OrderBy` translates non-string members
fine. `SearchableColumns` cannot: `ApplySearch` emits
`{col} != null and {col}.Contains(@0)` with no `.ToString()` call, and EF Core
throws **at query-translation time, not at compile time**, the first time someone
actually searches a numeric, boolean, or enum column added there. `IsActive` is
sortable above but deliberately absent from `SearchableColumns` for exactly this
reason. If you add a field and want it searchable, confirm its CLR type is
`string` before adding it to that list — see `docs/CONVENTIONS.md`'s
"`DataTableOptions.SearchableColumns` may name string columns only".

## What the generator does not do

Four things a first-time user gets stuck on, because each one *looks* like it
should have been automatic:

1. **The generated SQL is not run for you.** `db/seed/NNN_<entities>.sql` is
   written to disk only. Run it yourself against the **client/tenant application
   database** (see the root README's "Database setup") before the module's
   endpoints have a table to read or write:

   ```powershell
   sqlcmd -S <server> -d <database> -i db/seed/NNN_<entities>.sql
   ```

2. **No permission is issued by generating the module.** `[HasPermission("<entity>.view")]`
   (and `.create`/`.edit`/`.delete`) is resolved from `app.Permissions` and
   `app.UserAccessTypePermissions` in this application's own database (ADR 0005).
   **Until you add the new strings to `app.Permissions` and grant them to a role, every one
   of this module's endpoints answers 403.** Follow the pattern in
   `references/database/Sql/App_Menus_And_Grants.sql`: insert the four strings into `app.Permissions`
   (the catalog is seeded in `App_Schema.sql` section 6.2), then add the module's menu row and the
   `app.UserAccessTypePermissions` grants for the access types that should have them to the grants script. The user does *not* need to re-authenticate — the grant
   applies on their next request. There is
   no seed step that fixes this — see the root README's "Where permission strings
   come from" and `docs/CONVENTIONS.md`'s "Permissions are `<module>.<action>`".

3. **No DI registration is written, and none is needed.** `AddApplication()`
   discovers every `Features/*Service` with a matching `I<Name>Service` by
   convention and registers it — there is no line to add, and no file to open for
   this step. If you go looking for where the new service gets registered, this is
   why you will not find one: the generator does not skip writing it, there simply
   isn't one to write.

4. **A module that stores files needs `Files:Root` set on every environment.** `IFileStore`
   (`LocalFileStore`) resolves its root from configuration the first time a service that uploads or
   downloads is built. `appsettings.json` ships it empty on purpose, so an unconfigured machine fails
   closed with `InvalidOperationException: Files:Root is not configured` rather than writing HR
   documents somewhere servable. Set the agreed folder `C:\systemroot\cas\system_documents\coretrack`
   (see `docs/modules/access.md`) in `appsettings.Development.json` / `appsettings.Production.json`, restart
   the API, and list it as step 0 of the module's test guide next to its SQL scripts. Each
   `FilePurpose` writes to its own subfolder (`FilePurposes.cs`). Coaching (Plan 04) was the first
   module to need it.

The generator's own closing output restates the first two as a numbered "Next"
list; treat it as the checklist, not just a log line.

## Home (Portal dashboard) sources

A CoreTrack record module that has an employee signature (Scorecard, Performance Evaluation,
Coaching, PIP, Violation, Attendance EVR, Policy Documents) also feeds Portal Home
(`docs/modules/dashboard.md`). Until it does, its Home row shows "—". The generator does not
write any of this. A module has up to three Home pieces: two source classes (below), a **My records
page**, and, for three modules only, a **tile source**.

### Sources: awaiting and recent

Add two classes in the module's `Features/<Module>` folder:

1. **Subclass the two bases** in `Application/Features/Dashboard`:
   `AwaitingSignatureSource<T>` (the row's count, BR-ACC-007) and `RecentActivitySource<T>`
   (Recent activity, BR-ACC-008). Do not implement `IAwaitingSignatureSource` /
   `IRecentActivitySource` directly: the bases enforce "about me" and the record scope.
2. **`ModuleKey` is the module's `DashboardModuleKeys` constant** (e.g.
   `=> DashboardModuleKeys.Pip;`), never a literal or a value computed from constructor state.
   `DashboardSourceKeyTests` fails CI on a key outside `DashboardModuleCatalog` or a second
   source for the same key.
3. **`Query()` returns available rows only** (ADR 0002: `!IsDeleted`, plus `IsActive` where the
   table has it).
4. **The awaiting predicate (`AwaitingEmployeeSignature`) is "Pending and no Employee
   signature"** in the module's own terms. The base already adds `subject == me` and returns 0
   for a login with no employee id; do not repeat either and do not apply `IRecordScope`
   (BR-ACC-002).
5. **The recent source declares its `ScopePolicy`** from `ScopePolicies`; the base scopes the
   query before ordering and limiting.
6. **`Project` must be SQL-translatable**, including `SubjectName` (a join or a mapped column,
   not a C# method call). Prove it with a relational test (SQLite, as
   `Dashboard/DashboardSourcesRelationalTests.cs` does); the InMemory provider would hide a
   client-side evaluation.
   - **`Action`** is a past-tense verb the client lower-cases into the sentence: "created",
     "signed", "acknowledged", "submitted".
   - **`ActorName`** is who performed the action, an HRIS employee name projected in SQL like
     `SubjectName`; null when the subject performed it (e.g. signing their own record) or the
     actor is unknown. With an actor the line reads "Maria Santos created Performance
     Evaluation #21 for Dana Lim"; without one, "Carlo Mendoza acknowledged Coaching #39" (open
     question (n)).
7. **No DI edit.** `DashboardSourceRegistration` scans Application and Infrastructure and
   registers every concrete source.
8. **Name the tests after the rules**: `BR_ACC_007_…` for the awaiting source (counts only my
   Pending unsigned records; signed, completed, deleted and other people's records add nothing)
   and `BR_ACC_008_…` for the recent source (out-of-scope records are absent).

### My records page

Home's module row links to the module's "My records" page, so the row's count and the page it opens
agree (open question (k)). Each module builds one:

1. **Route** `/<module base>/my-records`, as a constant in `src/app/routes/routes.config.tsx`. The
   routes are fixed by `DashboardModuleCatalog` (`Application/Features/Dashboard/DashboardModules.cs`):
   `/scorecards/my-records`, `/performance-evaluations/my-records`, `/coaching/my-records`,
   `/pips/my-records`, `/violation-reports/my-records`, `/policies/my-records`; Attendance EVR
   keeps `/trainee-attendance/my-evrs`. The page title is the catalog's `RecordsTitle`.
2. **Content:** only records about the signed-in employee (`SubjectEmployeeId = me`), through the
   module's `GET /mine`, which also goes through `IRecordScope` like every record service. The page
   lists every status; the row's count is Pending unsigned records only (BR-ACC-007).
3. **Menu row:** a `My Records` row for the route in `references/database/Sql/App_Menus_And_Grants.sql`
   (the fresh-build `#Menus` table and the align script), granted to all 8 access types,
   including HR (BR-ACC-002; HR-only edge: open question (d)).
   Home links a row only when its route is among the caller's menu paths (Plan 01 A4), so
   without this row the count shows without a link.
4. **Client:** page of 100 lines or fewer, logic in a pure `.ts`, under the module's own permission guard.

### Tile sources (Plans 05, 06 and 07 only)

Home's four summary tiles are a fixed catalog (`DashboardTileCatalog`; keys in `DashboardTileKeys`:
`awaiting`, `open-pips`, `violations-30-days`, `policy-acknowledgement`). `HomeService` computes
`awaiting` itself from the awaiting sources (BR-ACC-007), so a tile source keyed `awaiting` fails
fast. The other three are filled by a module class implementing `IHomeTileSource`
(`Application/Features/Dashboard/IHomeTileSource.cs`):

1. **`TileKey`** is the `DashboardTileKeys` constant, never a literal. `DashboardSourceKeyTests`
   fails CI on a key outside `DashboardTileCatalog.SourceKeys` or a second source for one key.
2. **`GetAsync` returns `HomeTileValue(Value, Hint)`;** a `percent` tile returns 0 to 100.
3. **Scope rule (BR-ACC-009 / BR-ACC-005):** every figure, the hint's figures included, comes from
   queries passed through `IRecordScope.ApplyAsync` under the module's `ScopePolicy`. Available rows
   only (ADR 0002). Dates come from `IDateTimeProvider` (Manila time), never the system clock.
4. **Called one at a time, and only for Team Lead and above and HR** (BR-ACC-009; sources share
   the request's DbContext). Do not add your own role check. A `percent` value outside 0 to 100 is
   clamped by `HomeService`; return 0 to 100 anyway.
5. **No DI edit:** `DashboardSourceRegistration` finds the class by assembly scan.
6. **Name the tests after the rule:** `BR_ACC_009_…` (an out-of-scope record is never counted; the
   hint follows the same scope; no matching records returns 0, not null).

## Adding a field

The generator produces exactly three fields: `Name` (`string`, required, max 150),
`Description` (`string?`, optional, max 500), `IsActive` (`bool`). It does not
accept a field list — a generator that guesses at an entity's shape produces code
you would have to delete, so anything beyond those three is a manual edit you make
after generating. Make the edit in this order, and each step explains why it comes
before the next:

1. **Entity** (`src/CAS.CoreTrack.Domain/Entities/CurrentApplication/Tables/<Entity>.cs`)
   — add the property. Nothing downstream can reference a field that doesn't exist
   here yet.
2. **Configuration** (`.../Infrastructure/Persistence/Configurations/.../<Entity>Configuration.cs`)
   — map it: `builder.Property(e => e.NewField).HasColumnName("new_field")…`, plus
   `HasMaxLength`/`IsRequired` as needed. The entity has no persistence attributes
   (see `docs/CONVENTIONS.md`'s snake_case rule), so until this step EF does not
   know the column exists, and nothing after this step will compile or query
   correctly without it.
3. **DTO** (`<Entity>Dtos.cs`) — add the field to `<Entity>Dto` and to
   `Create<Entity>Request`/`Update<Entity>Request` as appropriate. The service and
   controller already move whole DTOs and requests around; they need the field on
   the type before they can carry it.
4. **Validator** (`<Entity>Validators.cs`) — add a `RuleFor` for the new field on
   whichever request(s) carry it. This is server-side and authoritative — it runs
   whether or not the client bothered to check anything.
5. **Schema** (`src/features/<entities>/schema.ts`) — mirror the same rule in the
   `yup` schema. This is for immediate feedback only; it is never trusted on its
   own (see `docs/CONVENTIONS.md`'s "Client validation mirrors the server's
   validators and is never trusted").
6. **Form field** (`components/<Entity>FormDialog.tsx`) — add the input, wired to
   the schema field added in the previous step. The schema has to exist first or
   there is nothing for the field to validate against.
7. **Column** (`components/columns.tsx`) — add it to the table if it should be
   visible in the list. This is last because it is the one step with no
   correctness dependency on anything else — the module works end-to-end without
   it, it is purely "can the user see it in the grid."

If you generated with `--table` and the new field should be sortable or
searchable, also add it to `SortableColumns`/`SearchableColumns` in the service's
`TableOptions` — see "`SearchableColumns` may name string columns only" above
before adding it there.

Remember the corresponding SQL: add the column to `db/seed/NNN_<entities>.sql`
yourself (or write a follow-up migration/script, per your project's own
convention) before step 2 will have anything to query against in a real database.

## Removing a module

```powershell
node tools/remove-module.mjs Invoice
```

Prompts for confirmation (type the entity name to confirm) unless you pass
`--force`; when stdin is not a TTY (a script, CI, a non-interactive terminal) it
refuses outright rather than hanging, and tells you to pass `--force`. Deletes the
same 14 files `generate-module.mjs` wrote and un-patches `routes.config.tsx` and
`router.tsx`.

It deliberately does **not** delete the generated seed SQL
(`db/seed/NNN_<entities>.sql`): that script may already have run against a real
database, and deleting the file would not undo the table it created — it would
just make the numbering lie about what has and hasn't been applied. If you are
removing a module that was never deployed, delete that file yourself.

The template's sample modules (`Category`, `Item`) no longer exist in this repo; the
reference slice is System Configuration (`Features/SystemMenus`, `Features/UserAccesses`,
`Features/UserAccessTypes`, `src/features/system-configuration`), which was not generated
by this tool, so do not point the script at it.

## Verifying the templates still work

`node tools/verify-templates.mjs` generates a throwaway probe module in both
shapes, builds the backend and type-checks the client with it present, asserts a
set of conventions a compiler can't see (no `try`/`catch` in the controller, all
four `[HasPermission]` verbs present, no hand-set timestamps, the client uses the
CRUD factories, the page stays within 100 lines, and more), then removes the probe
and confirms the tree is clean again. Run it after changing anything the templates
depend on — `createCrudApi`, `IQueryExecutor`, `DataTableOptions`, `AddApplication`'s
discovery convention, etc. — because that is exactly the drift this script exists
to catch; see `docs/CONVENTIONS.md`'s "Generated modules" section.

> **Warning: the script resets the working tree.** Its cleanup runs `git checkout -- .` (every
> tracked file back to `HEAD`) and `git clean -fdq src references/database/Sql/Generated` (every
> untracked file there deleted), on success and on failure. Any uncommitted edit is lost, yours or
> anyone else's in the same checkout. **Commit first**, confirm `git status` is clean, and never run
> it while another person or agent has uncommitted work in the repo. If a client build rewrote
> `public/mockServiceWorker.js`, `git restore` it before you start.
