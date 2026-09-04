# CAS System Template — Tooling Implementation Plan (Plan 3 of 3)

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Turn this repository from a good starting point into a template you generate from — one command that names a new project, one that scaffolds a module across all four backend layers and the client, one that removes it, and a conformance check that stops the generator silently drifting from the code it generates.

**Architecture:** Three plain Node ESM scripts under `tools/`, sharing one naming module. `init-project.mjs` rewrites every template token and renames the projects, then deletes itself. `generate-module.mjs` reads parameterised templates from `tools/templates/` and writes 14 files plus two router edits and a SQL migration. `verify-templates.mjs` generates a throwaway module, proves the whole solution still builds and type-checks with it present, then removes it and asserts the tree is clean again — which is the anti-drift guarantee that matters: if the shared machinery changes incompatibly, the templates stop compiling.

**Tech Stack:** Node 20+ ESM, zero dependencies (`node:fs`, `node:path`, `node:child_process` only). No build step, no install — the scripts must run from a fresh clone.

**Spec:** `docs/superpowers/specs/2026-09-03-cas-system-template-design.md` — section 10 is the tooling design; sections 2 and 5 bind the whole template.

**Predecessors:** Plan 1 (backend, branch `feat/backend-foundation`, 17 commits) and Plan 2 (client, branch `feat/client-foundation`, 23 commits) are complete and reviewed. This plan builds on `feat/client-foundation`.

---

## Global Constraints

- **Node ESM, zero dependencies.** `.mjs` files using only Node built-ins. A developer with a fresh clone and `node` on PATH must be able to run every script before `npm install`.
- **Cross-platform.** Scripts run from PowerShell and from bash. Use `node:path` for every path; never shell out for file operations; never assume a POSIX shell.
- **Idempotent or refusing.** Each script either does nothing harmful when re-run, or detects the situation and exits with a clear message. Never half-apply a rename.
- **Refuse to run on a dirty tree** for anything destructive (`init-project`, `remove-module`, `verify-templates`) — the user's uncommitted work must never be collateral.
- **Exact template tokens this repository uses today**, verified against the tree:
  - Namespace and project prefix: `CAS.SystemTemplate` (84 `.cs` files, 4 project/config files)
  - Solution file: `CAS.SystemTemplate.Web.sln`
  - Project folders: `src/CAS.SystemTemplate.{Domain,Application,Infrastructure,Web.Server}`
  - Client folder: `src/cas.systemtemplate.web.client`
  - Client package name: `cas-systemtemplate-web-client`
  - Vite `base`: `/cas/systemtemplate/` (the router reads `import.meta.env.BASE_URL`, so it needs no separate edit)
  - `index.html` title: `CAS System Template`
  - Database connection name: `System_Template` (`CurrentApplicationConnectionStringResolver.ConnectionName`)
  - Swagger title: `CAS System Template API`
  - Dev ports: `https://localhost:7013`, `http://localhost:5183`
- **Permission strings stay `<module>.<action>`**, lowercase, singular module — `invoice.view|create|edit|delete`.
- **No DI registration is generated.** `AddApplication()` registers any `Features/*Service` with a matching `I{Name}Service` by convention. A generated registration line would be dead code.
- **Generated code must satisfy the same conventions as hand-written code** — no `try/catch` in controllers, no `DateTime.Now`, services return `ApiResponse<T>`, features reach the API only through the factories, pages ≤ 100 lines.

---

## What one module actually is

Verified against the Categories module in the tree — **14 files, two edits, one SQL script**:

**Backend (7):**
```
src/CAS.SystemTemplate.Domain/Entities/CurrentApplication/Tables/<Entity>.cs
src/CAS.SystemTemplate.Infrastructure/Persistence/Configurations/CurrentApplication/Tables/<Entity>Configuration.cs
src/CAS.SystemTemplate.Application/Features/<Entities>/<Entity>Dtos.cs
src/CAS.SystemTemplate.Application/Features/<Entities>/<Entity>Validators.cs
src/CAS.SystemTemplate.Application/Features/<Entities>/I<Entity>Service.cs
src/CAS.SystemTemplate.Application/Features/<Entities>/<Entity>Service.cs
src/CAS.SystemTemplate.Web.Server/Controllers/<Entities>Controller.cs
```

**Client (7):**
```
src/cas.systemtemplate.web.client/src/features/<entities>/types.ts
src/cas.systemtemplate.web.client/src/features/<entities>/api.ts
src/cas.systemtemplate.web.client/src/features/<entities>/queries.ts
src/cas.systemtemplate.web.client/src/features/<entities>/schema.ts
src/cas.systemtemplate.web.client/src/features/<entities>/components/columns.tsx
src/cas.systemtemplate.web.client/src/features/<entities>/components/<Entity>FormDialog.tsx
src/cas.systemtemplate.web.client/src/features/<entities>/pages/<Entities>Page.tsx
```

**Edits (2):** a `ROUTES` entry in `src/app/routes/routes.config.tsx`, and an import plus a guarded route in `src/app/routes/router.tsx`.

**SQL (1):** `db/seed/0NN_<entities>.sql` — an idempotent `CREATE TABLE` plus a `system_menus` insert.

---

## File Structure

```
tools/
├─ lib/
│  └─ naming.mjs            Every name derivation. One source of truth.
├─ templates/
│  ├─ backend/              7 .tmpl files, simple shape
│  ├─ backend-table/        3 .tmpl overrides for --table
│  ├─ client/               7 .tmpl files, simple shape
│  ├─ client-table/         3 .tmpl overrides for --table
│  └─ sql/
│     └─ module.sql.tmpl
├─ init-project.mjs         Rename the template into a real project. Self-deleting.
├─ generate-module.mjs      Scaffold a module across both sides.
├─ remove-module.mjs        Reverse it.
└─ verify-templates.mjs     Prove the templates still compile against the machinery.
docs/ADDING-A-MODULE.md     The walkthrough the generator makes almost unnecessary.
```

---

### Task 1: The naming module

**Files:**
- Create: `tools/lib/naming.mjs`, `tools/lib/naming.selfcheck.mjs`

**Interfaces:**
- Consumes: nothing.
- Produces: `deriveNames(input, pluralOverride?)` returning a frozen object with `Entity`, `entity`, `Entities`, `entities`, `entitiesSnake`, `route`, `permissionPrefix`; and `pluralize(word)`. Tasks 5-8 all import this — every other script derives names only through it, so a pluralisation quirk is fixed in one place.

- [ ] **Step 1: Write the naming module**

`tools/lib/naming.mjs`:

```js
/**
 * Every name a generated module needs, derived from one PascalCase singular.
 * This is the single source of truth: no other script may derive a name itself,
 * so an irregular plural is fixed here once rather than in four places.
 */

/**
 * English pluralisation, good enough for entity names.
 * Covers the cases this template actually hits: Category -> Categories (y after
 * a consonant), Box -> Boxes (sibilant), Invoice -> Invoices (default).
 * Anything irregular takes the --plural override rather than a rule here.
 */
export function pluralize(word) {
  if (/[^aeiouAEIOU]y$/.test(word)) return `${word.slice(0, -1)}ies`;
  if (/(s|x|z|ch|sh)$/i.test(word)) return `${word}es`;
  return `${word}s`;
}

function lowerFirst(value) {
  return value.charAt(0).toLowerCase() + value.slice(1);
}

/** PascalCase -> snake_case: UnitPrice -> unit_price, Invoice -> invoice. */
export function toSnake(value) {
  return value
    .replace(/([a-z0-9])([A-Z])/g, "$1_$2")
    .replace(/([A-Z]+)([A-Z][a-z])/g, "$1_$2")
    .toLowerCase();
}

/**
 * @param {string} input PascalCase singular, e.g. "Invoice"
 * @param {string} [pluralOverride] PascalCase plural for irregulars, e.g. "People"
 */
export function deriveNames(input, pluralOverride) {
  if (!/^[A-Z][A-Za-z0-9]*$/.test(input)) {
    throw new Error(
      `Module name must be PascalCase with no spaces or punctuation. Got: "${input}"`,
    );
  }
  if (pluralOverride && !/^[A-Z][A-Za-z0-9]*$/.test(pluralOverride)) {
    throw new Error(`--plural must also be PascalCase. Got: "${pluralOverride}"`);
  }

  const Entity = input;
  const Entities = pluralOverride ?? pluralize(Entity);

  if (Entities === Entity) {
    throw new Error(
      `Plural of "${Entity}" equals the singular. Pass --plural=<Plural> so the ` +
        `route, folder and controller do not collide with the entity.`,
    );
  }

  return Object.freeze({
    Entity,                                  // Invoice
    entity: lowerFirst(Entity),              // invoice
    Entities,                                // Invoices
    entities: lowerFirst(Entities),          // invoices
    entitiesSnake: toSnake(Entities),        // invoices
    route: `/${lowerFirst(Entities)}`,       // /invoices
    permissionPrefix: lowerFirst(Entity),    // invoice
  });
}
```

- [ ] **Step 2: Write the self-check**

There is no test suite in this project, so each script carries a self-check that a human or CI can run. `tools/lib/naming.selfcheck.mjs`:

```js
import { deriveNames, pluralize, toSnake } from "./naming.mjs";

let failures = 0;

function check(label, actual, expected) {
  if (actual !== expected) {
    console.error(`FAIL ${label}: expected ${JSON.stringify(expected)}, got ${JSON.stringify(actual)}`);
    failures += 1;
  }
}

check("pluralize Category", pluralize("Category"), "Categories");
check("pluralize Item", pluralize("Item"), "Items");
check("pluralize Invoice", pluralize("Invoice"), "Invoices");
check("pluralize Box", pluralize("Box"), "Boxes");
check("pluralize Address", pluralize("Address"), "Addresses");
check("pluralize Day (vowel+y)", pluralize("Day"), "Days");
check("toSnake UnitPrice", toSnake("UnitPrice"), "unit_price");
check("toSnake Invoices", toSnake("Invoices"), "invoices");

const invoice = deriveNames("Invoice");
check("Entity", invoice.Entity, "Invoice");
check("entity", invoice.entity, "invoice");
check("Entities", invoice.Entities, "Invoices");
check("entities", invoice.entities, "invoices");
check("entitiesSnake", invoice.entitiesSnake, "invoices");
check("route", invoice.route, "/invoices");
check("permissionPrefix", invoice.permissionPrefix, "invoice");

const category = deriveNames("Category");
check("Category plural", category.Entities, "Categories");
check("Category route", category.route, "/categories");

const person = deriveNames("Person", "People");
check("override plural", person.Entities, "People");
check("override route", person.route, "/people");

for (const [label, fn] of [
  ["lowercase input rejected", () => deriveNames("invoice")],
  ["spaced input rejected", () => deriveNames("Sales Invoice")],
  ["uncountable rejected", () => deriveNames("Equipment", "Equipment")],
]) {
  try {
    fn();
    console.error(`FAIL ${label}: expected a throw`);
    failures += 1;
  } catch {
    /* expected */
  }
}

if (failures > 0) {
  console.error(`\n${failures} naming self-check failure(s).`);
  process.exit(1);
}
console.log("naming self-check: all assertions passed");
```

- [ ] **Step 3: Verify**

```powershell
node tools/lib/naming.selfcheck.mjs
```

Expected: `naming self-check: all assertions passed`, exit code 0.

- [ ] **Step 4: Commit**

```bash
git add tools/lib
git commit -m "feat(tools): add module naming derivation and self-check"
```

---

### Task 2: `init-project.mjs`

**Files:**
- Create: `tools/init-project.mjs`

**Interfaces:**
- Consumes: nothing (deliberately standalone — it must run before anything else and survive its own deletion of the rest).
- Produces: the command a developer runs once, `node tools/init-project.mjs CAS.Payroll.Web`.

- [ ] **Step 1: Understand exactly what must change**

Verified against the tree. The script rewrites, in this order:

1. **File contents** — every occurrence of these literals, across all tracked text files except `docs/superpowers/**` (which is process history and gets deleted, not rewritten):
   - `CAS.SystemTemplate` → `CAS.Payroll` (namespaces, csproj, sln, using statements — 84 `.cs` files plus 4 project files)
   - `cas.systemtemplate.web.client` → `cas.payroll.web.client`
   - `cas-systemtemplate-web-client` → `cas-payroll-web-client`
   - `/cas/systemtemplate/` → `/cas/payroll/`
   - `CAS System Template API` → `CAS Payroll API`
   - `CAS System Template` → `CAS Payroll` (title, README, docs prose — must run *after* the API-title replacement so it does not shadow it)
   - `System_Template` → `Payroll`
2. **Paths** — the four project folders, the client folder, the `.csproj` filenames, and the `.sln` filename.
3. **Deletions** — `docs/superpowers/`, and the script itself.

**Ordering matters twice:** the longer literal must be replaced before the shorter one it contains (`CAS System Template API` before `CAS System Template`), and contents must be rewritten before paths move, or the path map goes stale.

- [ ] **Step 2: Write the script**

`tools/init-project.mjs`:

```js
#!/usr/bin/env node
/**
 * Turns this template into a named project. Run once, from the repository root:
 *
 *   node tools/init-project.mjs CAS.Payroll.Web
 *
 * Rewrites every template token, renames the projects and the solution, drops
 * the planning history, and deletes itself. Refuses to run on a dirty tree so a
 * partial rename can always be undone with `git checkout .`.
 */
import { execFileSync } from "node:child_process";
import { existsSync, readFileSync, renameSync, rmSync, writeFileSync } from "node:fs";
import path from "node:path";

const root = process.cwd();

function fail(message) {
  console.error(`\n  ${message}\n`);
  process.exit(1);
}

function git(...args) {
  return execFileSync("git", args, { cwd: root, encoding: "utf8" });
}

// ---------- arguments ----------

const raw = process.argv[2];
if (!raw) {
  fail(
    "Usage: node tools/init-project.mjs <Company.Product.Web>\n" +
      "  e.g. node tools/init-project.mjs CAS.Payroll.Web",
  );
}
if (!/^[A-Za-z][A-Za-z0-9]*(\.[A-Za-z][A-Za-z0-9]*)+$/.test(raw)) {
  fail(`Project name must be dot-separated PascalCase, e.g. CAS.Payroll.Web. Got: "${raw}"`);
}

// "CAS.Payroll.Web" -> prefix "CAS.Payroll", product "Payroll"
const prefix = raw.endsWith(".Web") ? raw.slice(0, -4) : raw;
const product = prefix.split(".").pop();
const lowerPrefix = prefix.toLowerCase();          // cas.payroll
const kebabPrefix = lowerPrefix.replace(/\./g, "-"); // cas-payroll
const basePath = `/${lowerPrefix.replace(/\./g, "/")}/`; // /cas/payroll/
const spacedName = prefix.split(".").join(" ");    // CAS Payroll

if (prefix === "CAS.SystemTemplate") {
  fail("That is the template's own name. Choose the name of your new system.");
}

// ---------- guards ----------

if (!existsSync(path.join(root, "CAS.SystemTemplate.Web.sln"))) {
  fail(
    "CAS.SystemTemplate.Web.sln not found. Run this from the repository root,\n" +
      "  and only once — it looks like this project has already been initialised.",
  );
}
if (git("status", "--porcelain").trim() !== "") {
  fail(
    "Working tree is dirty. Commit or stash first so a partial rename can be\n" +
      "  undone with `git checkout .`.",
  );
}

// ---------- content replacements, longest first ----------

const replacements = [
  ["CAS System Template API", `${spacedName} API`],
  ["cas-systemtemplate-web-client", `${kebabPrefix}-web-client`],
  ["cas.systemtemplate.web.client", `${lowerPrefix}.web.client`],
  ["/cas/systemtemplate/", basePath],
  ["CAS.SystemTemplate", prefix],
  ["CAS System Template", spacedName],
  ["System_Template", product],
];

const BINARY = new Set([".png", ".jpg", ".jpeg", ".gif", ".ico", ".svg", ".woff", ".woff2", ".ttf", ".pdf", ".mp4"]);

const tracked = git("ls-files").split("\n").map((line) => line.trim()).filter(Boolean);

let filesChanged = 0;
for (const relative of tracked) {
  if (relative.startsWith("docs/superpowers/")) continue;   // deleted below
  if (relative === "tools/init-project.mjs") continue;      // deleted below
  if (BINARY.has(path.extname(relative).toLowerCase())) continue;

  const absolute = path.join(root, relative);
  const before = readFileSync(absolute, "utf8");
  let after = before;
  for (const [from, to] of replacements) after = after.split(from).join(to);

  if (after !== before) {
    writeFileSync(absolute, after);
    filesChanged += 1;
  }
}

// ---------- path renames, deepest first ----------

const renames = [
  ["src/CAS.SystemTemplate.Domain/CAS.SystemTemplate.Domain.csproj", `src/CAS.SystemTemplate.Domain/${prefix}.Domain.csproj`],
  ["src/CAS.SystemTemplate.Application/CAS.SystemTemplate.Application.csproj", `src/CAS.SystemTemplate.Application/${prefix}.Application.csproj`],
  ["src/CAS.SystemTemplate.Infrastructure/CAS.SystemTemplate.Infrastructure.csproj", `src/CAS.SystemTemplate.Infrastructure/${prefix}.Infrastructure.csproj`],
  ["src/CAS.SystemTemplate.Web.Server/CAS.SystemTemplate.Web.Server.csproj", `src/CAS.SystemTemplate.Web.Server/${prefix}.Web.Server.csproj`],
  ["src/CAS.SystemTemplate.Domain", `src/${prefix}.Domain`],
  ["src/CAS.SystemTemplate.Application", `src/${prefix}.Application`],
  ["src/CAS.SystemTemplate.Infrastructure", `src/${prefix}.Infrastructure`],
  ["src/CAS.SystemTemplate.Web.Server", `src/${prefix}.Web.Server`],
  ["src/cas.systemtemplate.web.client", `src/${lowerPrefix}.web.client`],
  ["CAS.SystemTemplate.Web.sln", `${prefix}.Web.sln`],
];

for (const [from, to] of renames) {
  const source = path.join(root, from);
  if (!existsSync(source)) continue;
  renameSync(source, path.join(root, to));
}

// ---------- cleanup ----------

rmSync(path.join(root, "docs", "superpowers"), { recursive: true, force: true });
rmSync(path.join(root, "tools", "init-project.mjs"), { force: true });

console.log(`
  Initialised ${prefix}.Web

    ${filesChanged} files rewritten, ${renames.length} paths renamed
    docs/superpowers/ removed, tools/init-project.mjs removed

  Next:
    1. Add a '${product}' row to database_connections in the super application DB
    2. Set ConnectionStrings:DefaultConnection in appsettings.Development.json
    3. Run db/seed/001_template_tables.sql against your application database
    4. dotnet build ${prefix}.Web.sln
    5. cd src/${lowerPrefix}.web.client && npm install && npm run dev

  Review the rename before committing:  git status
`);
```

- [ ] **Step 3: Verify — on a throwaway clone, never in place**

This script is destructive by design and deletes itself, so verify it in a copy:

```powershell
cd C:\Source\New
git clone --no-hardlinks CAS.SystemTemplate.Web init-test
cd init-test
git checkout feat/client-foundation
node tools/init-project.mjs CAS.Payroll.Web
```

Expected, all of which you must check and paste:
- The summary prints, naming a plausible file count (roughly 90+)
- `ls` shows `CAS.Payroll.Web.sln` and `src/CAS.Payroll.Domain`, `src/CAS.Payroll.Application`, `src/CAS.Payroll.Infrastructure`, `src/CAS.Payroll.Web.Server`, `src/cas.payroll.web.client`
- `git grep -c "CAS.SystemTemplate"` → **no matches**
- `git grep -c "System_Template"` → **no matches**
- `git grep -n "Payroll" src/CAS.Payroll.Domain/Common/BaseEntity.cs` → shows the rewritten namespace
- `grep -n "base:" src/cas.payroll.web.client/vite.config.ts` → `/cas/payroll/`
- `grep -n '"name"' src/cas.payroll.web.client/package.json` → `cas-payroll-web-client`
- `grep -rn "Payroll API" src/CAS.Payroll.Web.Server/Extensions/ServiceCollectionExtensions.cs` → the Swagger title
- `grep -n "ConnectionName" src/CAS.Payroll.Infrastructure/Identity/CurrentApplicationConnectionStringResolver.cs` → `"Payroll"`
- `docs/superpowers/` is gone; `tools/init-project.mjs` is gone
- `dotnet build CAS.Payroll.Web.sln` → **Build succeeded**
- `cd src/cas.payroll.web.client; npm install; npm run typecheck; npm run build` → all clean

Then delete the clone: `cd C:\Source\New; Remove-Item -Recurse -Force init-test`.

Also verify both guards, in a second fresh clone:
- Running it twice: the second run must exit with the "already initialised" message, not a stack trace
- Running with a dirty tree (touch any file first): must exit with the dirty-tree message

- [ ] **Step 4: Commit**

```bash
git add tools/init-project.mjs
git commit -m "feat(tools): add init-project rename script"
```

---

### Task 3: Backend templates, simple shape

**Files:**
- Create: 7 files under `tools/templates/backend/`

**Interfaces:**
- Consumes: nothing at runtime; derived by hand from the Categories module.
- Produces: the `.tmpl` files Task 5's generator renders. Placeholders are `__Entity__`, `__entity__`, `__Entities__`, `__entities__`, `__entities_snake__`, `__permission__`.

- [ ] **Step 1: Understand the derivation rule**

Each template is the corresponding **Categories** file with names replaced by placeholders and Category-specific domain content generalised. The derivation below is exhaustive — apply exactly these changes and nothing else, so the generated module is the Categories module's structure with none of its subject matter.

Placeholders, for a module named `Invoice`: `__Entity__`→`Invoice`, `__entity__`→`invoice`, `__Entities__`→`Invoices`, `__entities__`→`invoices`, `__entities_snake__`→`invoices`, `__permission__`→`invoice`.

- [ ] **Step 2: `tools/templates/backend/Domain/__Entity__.cs.tmpl`**

From `src/CAS.SystemTemplate.Domain/Entities/CurrentApplication/Tables/Category.cs`:
- rename the class `Category` → `__Entity__`
- **delete** the `public ICollection<Item> Items { get; set; } = [];` line and the blank line above it — a generated module has no children
- keep `Name`, `Description`, `IsActive`, and the four audit properties, and the `: BaseEntity, IAuditableEntity` base list

```csharp
using CAS.SystemTemplate.Domain.Common;

namespace CAS.SystemTemplate.Domain.Entities.CurrentApplication.Tables;

public class __Entity__ : BaseEntity, IAuditableEntity
{
	public string Name { get; set; } = null!;
	public string? Description { get; set; }
	public bool IsActive { get; set; } = true;

	public DateTime CreatedAt { get; set; }
	public string? CreatedBy { get; set; }
	public DateTime? UpdatedAt { get; set; }
	public string? UpdatedBy { get; set; }
}
```

- [ ] **Step 3: `tools/templates/backend/Infrastructure/__Entity__Configuration.cs.tmpl`**

From `CategoryConfiguration.cs`, with `categories` → `__entities_snake__`, `Category` → `__Entity__`, and the unique index kept (a generated module's `Name` should be unique by default, and the service's conflict check depends on it) but renamed to `UX___entities_snake___name`. **Keep the `.HasFilter("[is_active] = 1")`** — the soft-delete convention requires it.

```csharp
using CAS.SystemTemplate.Domain.Entities.CurrentApplication.Tables;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.SystemTemplate.Infrastructure.Persistence.Configurations.CurrentApplication.Tables;

public class __Entity__Configuration : IEntityTypeConfiguration<__Entity__>
{
	public void Configure(EntityTypeBuilder<__Entity__> builder)
	{
		builder.ToTable("__entities_snake__");
		builder.HasKey(e => e.Id);

		builder.Property(e => e.Id).HasColumnName("id");
		builder.Property(e => e.Name).IsRequired().HasMaxLength(150).HasColumnName("name");
		builder.Property(e => e.Description).HasMaxLength(500).HasColumnName("description");
		builder.Property(e => e.IsActive).HasColumnName("is_active");
		builder.Property(e => e.CreatedAt).HasColumnType("datetime").HasColumnName("created_at");
		builder.Property(e => e.CreatedBy).HasMaxLength(50).HasColumnName("created_by");
		builder.Property(e => e.UpdatedAt).HasColumnType("datetime").HasColumnName("updated_at");
		builder.Property(e => e.UpdatedBy).HasMaxLength(50).HasColumnName("updated_by");

		builder.HasIndex(e => e.Name)
			.IsUnique()
			.HasFilter("[is_active] = 1")
			.HasDatabaseName("UX___entities_snake___name");
	}
}
```

**Note the deliberate omission:** no `.HasDefaultValue(true)` on `IsActive`. A final review of Plan 1 found that `HasDefaultValue` marks the property `ValueGenerated.OnAdd`, so EF omits it from the INSERT when it holds `false` — silently creating active rows. The SQL default covers external inserts.

- [ ] **Step 4: The four Application templates**

`tools/templates/backend/Application/__Entity__Dtos.cs.tmpl` — from `CategoryDtos.cs`, names replaced:

```csharp
namespace CAS.SystemTemplate.Application.Features.__Entities__;

public sealed record __Entity__Dto(
	int Id,
	string Name,
	string? Description,
	bool IsActive,
	DateTime CreatedAt,
	DateTime? UpdatedAt);

public sealed record Create__Entity__Request(string Name, string? Description);

public sealed record Update__Entity__Request(string Name, string? Description, bool IsActive);
```

`tools/templates/backend/Application/__Entity__Validators.cs.tmpl` — from `CategoryValidators.cs`:

```csharp
using FluentValidation;

namespace CAS.SystemTemplate.Application.Features.__Entities__;

public sealed class Create__Entity__RequestValidator : AbstractValidator<Create__Entity__Request>
{
	public Create__Entity__RequestValidator()
	{
		RuleFor(x => x.Name).NotEmpty().MaximumLength(150);
		RuleFor(x => x.Description).MaximumLength(500);
	}
}

public sealed class Update__Entity__RequestValidator : AbstractValidator<Update__Entity__Request>
{
	public Update__Entity__RequestValidator()
	{
		RuleFor(x => x.Name).NotEmpty().MaximumLength(150);
		RuleFor(x => x.Description).MaximumLength(500);
	}
}
```

`tools/templates/backend/Application/I__Entity__Service.cs.tmpl` — from `ICategoryService.cs`:

```csharp
using CAS.SystemTemplate.Application.Common.Models;

namespace CAS.SystemTemplate.Application.Features.__Entities__;

public interface I__Entity__Service
{
	Task<ApiResponse<List<__Entity__Dto>>> GetAllAsync(CancellationToken ct = default);
	Task<ApiResponse<__Entity__Dto>> GetByIdAsync(int id, CancellationToken ct = default);
	Task<ApiResponse<List<DropDownDto>>> GetDropDownAsync(CancellationToken ct = default);
	Task<ApiResponse<__Entity__Dto>> CreateAsync(Create__Entity__Request request, CancellationToken ct = default);
	Task<ApiResponse<__Entity__Dto>> UpdateAsync(int id, Update__Entity__Request request, CancellationToken ct = default);
	Task<ApiResponse> DeleteAsync(int id, CancellationToken ct = default);
}
```

`tools/templates/backend/Application/__Entity__Service.cs.tmpl` — from `CategoryService.cs`, names replaced. Keep every behaviour: the `Repository` shorthand property, `ProjectToType` projections through `IQueryExecutor`, the active-scoped conflict checks in create **and** update, the `Adapt` after save, and the soft delete. Change only the two user-facing message strings to use the entity name:

```csharp
using CAS.SystemTemplate.Application.Common.Exceptions;
using CAS.SystemTemplate.Application.Common.Interfaces;
using CAS.SystemTemplate.Application.Common.Models;
using CAS.SystemTemplate.Domain.Entities.CurrentApplication.Tables;
using Mapster;

namespace CAS.SystemTemplate.Application.Features.__Entities__;

public sealed class __Entity__Service(IUnitOfWork unitOfWork, IQueryExecutor executor) : I__Entity__Service
{
	private IGenericRepository<__Entity__> Repository => unitOfWork.Repository<__Entity__>();

	public async Task<ApiResponse<List<__Entity__Dto>>> GetAllAsync(CancellationToken ct = default)
	{
		var data = await executor.ToListAsync(
			Repository.Query().OrderBy(e => e.Name).ProjectToType<__Entity__Dto>(), ct);

		return ApiResponses.Ok(data);
	}

	public async Task<ApiResponse<__Entity__Dto>> GetByIdAsync(int id, CancellationToken ct = default)
	{
		var data = await executor.FirstOrDefaultAsync(
			Repository.Query().Where(e => e.Id == id).ProjectToType<__Entity__Dto>(), ct)
			?? throw NotFoundException.For(nameof(__Entity__), id);

		return ApiResponses.Ok(data);
	}

	public async Task<ApiResponse<List<DropDownDto>>> GetDropDownAsync(CancellationToken ct = default)
	{
		var data = await executor.ToListAsync(
			Repository.Query()
				.Where(e => e.IsActive)
				.OrderBy(e => e.Name)
				.Select(e => new DropDownDto(e.Id, e.Name)), ct);

		return ApiResponses.Ok(data);
	}

	public async Task<ApiResponse<__Entity__Dto>> CreateAsync(
		Create__Entity__Request request, CancellationToken ct = default)
	{
		if (await Repository.ExistsAsync(e => e.Name == request.Name && e.IsActive, ct))
			throw new ConflictException($"A __entity__ named '{request.Name}' already exists.");

		var entity = new __Entity__
		{
			Name = request.Name,
			Description = request.Description,
			IsActive = true
		};

		// CreatedAt/CreatedBy are stamped by AuditableEntityInterceptor.
		await Repository.AddAsync(entity, ct);
		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok(entity.Adapt<__Entity__Dto>(), "__Entity__ created.");
	}

	public async Task<ApiResponse<__Entity__Dto>> UpdateAsync(
		int id, Update__Entity__Request request, CancellationToken ct = default)
	{
		var entity = await Repository.GetByIdAsync(id, ct)
			?? throw NotFoundException.For(nameof(__Entity__), id);

		if (await Repository.ExistsAsync(e => e.Name == request.Name && e.Id != id && e.IsActive, ct))
			throw new ConflictException($"A __entity__ named '{request.Name}' already exists.");

		entity.Name = request.Name;
		entity.Description = request.Description;
		entity.IsActive = request.IsActive;

		Repository.Update(entity);
		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok(entity.Adapt<__Entity__Dto>(), "__Entity__ updated.");
	}

	public async Task<ApiResponse> DeleteAsync(int id, CancellationToken ct = default)
	{
		var entity = await Repository.GetByIdAsync(id, ct)
			?? throw NotFoundException.For(nameof(__Entity__), id);

		// Soft delete: rows may be referenced by other records.
		entity.IsActive = false;

		Repository.Update(entity);
		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok("__Entity__ deactivated.");
	}
}
```

- [ ] **Step 5: `tools/templates/backend/WebServer/__Entities__Controller.cs.tmpl`**

From `CategoriesController.cs`, names and permission strings replaced:

```csharp
using CAS.SystemTemplate.Application.Common.Models;
using CAS.SystemTemplate.Application.Features.__Entities__;
using CAS.SystemTemplate.Web.Server.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CAS.SystemTemplate.Web.Server.Controllers;

[Route("api/__entities__")]
public class __Entities__Controller(I__Entity__Service service) : ApiControllerBase
{
	[HttpGet]
	[HasPermission("__permission__.view")]
	public async Task<ActionResult<ApiResponse<List<__Entity__Dto>>>> GetAll(CancellationToken ct) =>
		Ok(await service.GetAllAsync(ct));

	[HttpGet("dropdown")]
	[HasPermission("__permission__.view")]
	public async Task<ActionResult<ApiResponse<List<DropDownDto>>>> GetDropDown(CancellationToken ct) =>
		Ok(await service.GetDropDownAsync(ct));

	[HttpGet("{id:int}")]
	[HasPermission("__permission__.view")]
	public async Task<ActionResult<ApiResponse<__Entity__Dto>>> GetById(int id, CancellationToken ct) =>
		Ok(await service.GetByIdAsync(id, ct));

	[HttpPost]
	[HasPermission("__permission__.create")]
	public async Task<ActionResult<ApiResponse<__Entity__Dto>>> Create(
		[FromBody] Create__Entity__Request request, CancellationToken ct) =>
		Ok(await service.CreateAsync(request, ct));

	[HttpPut("{id:int}")]
	[HasPermission("__permission__.edit")]
	public async Task<ActionResult<ApiResponse<__Entity__Dto>>> Update(
		int id, [FromBody] Update__Entity__Request request, CancellationToken ct) =>
		Ok(await service.UpdateAsync(id, request, ct));

	[HttpDelete("{id:int}")]
	[HasPermission("__permission__.delete")]
	public async Task<ActionResult<ApiResponse>> Delete(int id, CancellationToken ct) =>
		Ok(await service.DeleteAsync(id, ct));
}
```

- [ ] **Step 6: Verify the templates are well-formed**

They are not compiled at this stage — Task 5's generator and Task 8's conformance check do that. What you can verify now:

```powershell
Get-ChildItem -Recurse tools/templates/backend -Filter *.tmpl | Measure-Object | Select-Object -ExpandProperty Count
```
Expected: **7**.

```powershell
Select-String -Path tools/templates/backend/*/*.tmpl -Pattern "Category|Categories" 
```
Expected: **no matches** — no Category-specific name survived the derivation.

```powershell
Select-String -Path tools/templates/backend/*/*.tmpl -Pattern "HasDefaultValue"
```
Expected: **no matches** — the `IsActive` default is deliberately omitted.

- [ ] **Step 7: Commit**

```bash
git add tools/templates/backend
git commit -m "feat(tools): add backend module templates"
```

---

### Task 4: Client templates, simple shape

**Files:**
- Create: 7 files under `tools/templates/client/`

**Interfaces:**
- Consumes: nothing at runtime; derived from `src/cas.systemtemplate.web.client/src/features/categories/`.
- Produces: the client `.tmpl` files Task 5 renders, using the same placeholders as Task 3.

- [ ] **Step 1: The four small files**

`tools/templates/client/types.ts.tmpl` — from `features/categories/types.ts`:

```ts
// Hand-written to match the server DTOs exactly. Once the API is reachable,
// `npm run gen:api-types` produces api.generated.ts from its OpenAPI document;
// treat any disagreement between the two as a bug in this file.

export interface __Entity__Dto {
  id: number;
  name: string;
  description?: string | null;
  isActive: boolean;
  createdAt: string;
  updatedAt?: string | null;
}

export interface Create__Entity__Request {
  name: string;
  description?: string | null;
}

export interface Update__Entity__Request {
  name: string;
  description?: string | null;
  isActive: boolean;
}
```

`tools/templates/client/api.ts.tmpl`:

```ts
import { createCrudApi } from "@shared/api/crudFactory";
import type {
  Create__Entity__Request,
  __Entity__Dto,
  Update__Entity__Request,
} from "@features/__entities__/types";

export const __entities__Api = createCrudApi<
  __Entity__Dto,
  Create__Entity__Request,
  Update__Entity__Request
>("__entities__");
```

`tools/templates/client/queries.ts.tmpl`:

```ts
import { createCrudQueries } from "@shared/api/queryFactory";
import { __entities__Api } from "@features/__entities__/api";
import type {
  Create__Entity__Request,
  __Entity__Dto,
  Update__Entity__Request,
} from "@features/__entities__/types";

export const __entity__Queries = createCrudQueries<
  __Entity__Dto,
  Create__Entity__Request,
  Update__Entity__Request
>("__entities__", __entities__Api);
```

`tools/templates/client/schema.ts.tmpl`:

```ts
import * as yup from "yup";

/** Mirrors Create__Entity__RequestValidator / Update__Entity__RequestValidator on
 *  the server. The server validates too — this is for immediate feedback, not trust. */
export const __entity__Schema = yup.object({
  name: yup.string().trim().required("Name is required.").max(150, "Name must be 150 characters or fewer."),
  description: yup.string().trim().max(500, "Description must be 500 characters or fewer.").nullable(),
  isActive: yup.boolean().required(),
});

export type __Entity__FormValues = yup.InferType<typeof __entity__Schema>;

export const __entity__Defaults: __Entity__FormValues = {
  name: "",
  description: "",
  isActive: true,
};
```

- [ ] **Step 2: `tools/templates/client/components/__Entity__FormDialog.tsx.tmpl`**

From `CategoryFormDialog.tsx` with names replaced. It calls the shared `applyServerErrors` helper extracted during Plan 2's final review, and uses the rest-destructure idiom for the create payload:

```tsx
import { useEffect } from "react";
import { useForm } from "react-hook-form";
import { yupResolver } from "@hookform/resolvers/yup";
import { toast } from "sonner";
import { FormDialog } from "@shared/components/common/FormDialog";
import { TextAreaField, TextField } from "@shared/components/common/fields";
import { ApiError } from "@shared/api/httpClient";
import { applyServerErrors } from "@shared/lib/applyServerErrors";
import { __entity__Queries } from "@features/__entities__/queries";
import {
  __entity__Defaults,
  __entity__Schema,
  type __Entity__FormValues,
} from "@features/__entities__/schema";
import type { __Entity__Dto } from "@features/__entities__/types";

interface __Entity__FormDialogProps {
  open: boolean;
  __entity__: __Entity__Dto | undefined;
  onClose: () => void;
}

export function __Entity__FormDialog({ open, __entity__, onClose }: __Entity__FormDialogProps) {
  const form = useForm<__Entity__FormValues>({
    resolver: yupResolver(__entity__Schema),
    defaultValues: __entity__Defaults,
  });

  const create = __entity__Queries.useCreate();
  const update = __entity__Queries.useUpdate();

  useEffect(() => {
    form.reset(
      __entity__
        ? {
            name: __entity__.name,
            description: __entity__.description ?? "",
            isActive: __entity__.isActive,
          }
        : __entity__Defaults,
    );
  }, [__entity__, open, form]);

  async function onSubmit(values: __Entity__FormValues) {
    try {
      if (__entity__) {
        await update.mutateAsync({ id: __entity__.id, payload: values });
        toast.success("__Entity__ updated.");
      } else {
        // isActive is not part of the create contract.
        const { isActive: _ignored, ...payload } = values;
        await create.mutateAsync(payload);
        toast.success("__Entity__ created.");
      }
      onClose();
    } catch (error) {
      if (applyServerErrors(form, __entity__Schema, error)) return;
      toast.error(error instanceof ApiError ? error.message : "Something went wrong.");
    }
  }

  return (
    <FormDialog
      open={open}
      title={__entity__ ? "Edit __entity__" : "New __entity__"}
      form={form}
      onSubmit={onSubmit}
      onClose={onClose}
    >
      <TextField name="name" label="Name" />
      <TextAreaField name="description" label="Description" />
    </FormDialog>
  );
}
```

**Before writing this template, read the real `CategoryFormDialog.tsx`** and match `applyServerErrors`' actual signature and import path — Plan 2's fix wave extracted it and this template must call it exactly as Categories does.

- [ ] **Step 3: `tools/templates/client/components/columns.tsx.tmpl`**

From `categories/components/columns.tsx`:

```tsx
import type { ColumnDef } from "@tanstack/react-table";
import { Pencil, Trash2 } from "lucide-react";
import { Badge } from "@shared/components/ui/badge";
import { Button } from "@shared/components/ui/button";
import { Can } from "@shared/components/common/Can";
import type { __Entity__Dto } from "@features/__entities__/types";

export function __entity__Columns(
  onEdit: (__entity__: __Entity__Dto) => void,
  onDelete: (__entity__: __Entity__Dto) => void,
): ColumnDef<__Entity__Dto, unknown>[] {
  return [
    { accessorKey: "name", header: "Name" },
    {
      accessorKey: "description",
      header: "Description",
      cell: ({ row }) => row.original.description ?? <span className="text-muted-foreground">—</span>,
    },
    {
      accessorKey: "isActive",
      header: "Status",
      cell: ({ row }) => (
        <Badge variant={row.original.isActive ? "default" : "secondary"}>
          {row.original.isActive ? "Active" : "Inactive"}
        </Badge>
      ),
    },
    {
      id: "actions",
      header: "",
      cell: ({ row }) => (
        <div className="flex justify-end gap-1">
          <Can permission="__permission__.edit">
            <Button variant="ghost" size="icon" onClick={() => onEdit(row.original)} aria-label="Edit">
              <Pencil className="h-4 w-4" />
            </Button>
          </Can>
          <Can permission="__permission__.delete">
            <Button variant="ghost" size="icon" onClick={() => onDelete(row.original)} aria-label="Deactivate">
              <Trash2 className="h-4 w-4" />
            </Button>
          </Can>
        </div>
      ),
    },
  ];
}
```

- [ ] **Step 4: `tools/templates/client/pages/__Entities__Page.tsx.tmpl`**

From `CategoriesPage.tsx`, names replaced and the copy generalised. **It must stay ≤ 100 lines after rendering** — Task 8's conformance check asserts this on the generated output.

```tsx
import { useState } from "react";
import { toast } from "sonner";
import { Button } from "@shared/components/ui/button";
import { Can } from "@shared/components/common/Can";
import { ConfirmDialog } from "@shared/components/common/ConfirmDialog";
import { DataTable } from "@shared/components/common/DataTable";
import { PageHeader } from "@shared/components/common/PageHeader";
import { useDisclosure } from "@shared/hooks/useDisclosure";
import { __Entity__FormDialog } from "@features/__entities__/components/__Entity__FormDialog";
import { __entity__Columns } from "@features/__entities__/components/columns";
import { __entity__Queries } from "@features/__entities__/queries";
import type { __Entity__Dto } from "@features/__entities__/types";

export default function __Entities__Page() {
  const { data, isLoading } = __entity__Queries.useList();
  const remove = __entity__Queries.useRemove();
  const formDialog = useDisclosure<__Entity__Dto>();
  const [pendingDelete, setPendingDelete] = useState<__Entity__Dto | undefined>();
  const [search, setSearch] = useState("");

  // Matches name only. A module whose users expect the search to also cover
  // description (or other fields) should extend this predicate accordingly.
  const rows = (data ?? []).filter((row) =>
    row.name.toLowerCase().includes(search.toLowerCase()),
  );

  async function confirmDelete() {
    if (!pendingDelete) return;
    try {
      await remove.mutateAsync(pendingDelete.id);
      toast.success("__Entity__ deactivated.");
    } catch {
      toast.error("Could not deactivate the __entity__.");
    } finally {
      setPendingDelete(undefined);
    }
  }

  return (
    <>
      <PageHeader
        title="__Entities__"
        action={
          <Can permission="__permission__.create">
            <Button onClick={() => formDialog.open()}>New __entity__</Button>
          </Can>
        }
      />

      <DataTable
        columns={__entity__Columns(formDialog.open, setPendingDelete)}
        data={rows}
        isLoading={isLoading}
        total={rows.length}
        page={1}
        pageSize={rows.length || 1}
        sortColumn="name"
        sortDirection="asc"
        search={search}
        onSearchChange={setSearch}
        onSort={() => undefined}
        onPageChange={() => undefined}
      />

      <__Entity__FormDialog
        open={formDialog.isOpen}
        __entity__={formDialog.data}
        onClose={formDialog.close}
      />

      <ConfirmDialog
        open={pendingDelete !== undefined}
        title="Deactivate __entity__?"
        description={`"${pendingDelete?.name}" will be hidden from pickers. Existing references keep it.`}
        confirmLabel="Deactivate"
        isPending={remove.isPending}
        onConfirm={confirmDelete}
        onCancel={() => setPendingDelete(undefined)}
      />
    </>
  );
}
```

- [ ] **Step 5: Verify**

```powershell
Get-ChildItem -Recurse tools/templates/client -Filter *.tmpl | Measure-Object | Select-Object -ExpandProperty Count
```
Expected: **7**.

```powershell
Select-String -Path tools/templates/client/*.tmpl,tools/templates/client/*/*.tmpl -Pattern "categor|Categor"
```
Expected: **no matches**.

- [ ] **Step 6: Commit**

```bash
git add tools/templates/client
git commit -m "feat(tools): add client module templates"
```

---

### Task 5: `generate-module.mjs`

**Files:**
- Create: `tools/generate-module.mjs`, `tools/templates/sql/module.sql.tmpl`
- Modify: `src/cas.systemtemplate.web.client/package.json` (add `create:module`)

**Interfaces:**
- Consumes: Task 1's `deriveNames`, Tasks 3-4's templates.
- Produces: `node tools/generate-module.mjs <Entity> [--plural=<Plural>]`, writing 14 files, patching `routes.config.tsx` and `router.tsx`, and emitting one SQL file. Task 6 extends it with `--table`; Tasks 7-8 depend on its exact output paths.

- [ ] **Step 1: The SQL template**

`tools/templates/sql/module.sql.tmpl`:

```sql
-- __Entities__ module. Idempotent; safe to re-run.

IF OBJECT_ID('__entities_snake__', 'U') IS NULL
CREATE TABLE __entities_snake__ (
    id           INT IDENTITY(1,1) NOT NULL CONSTRAINT PK___entities_snake__ PRIMARY KEY,
    name         NVARCHAR(150)  NOT NULL,
    description  NVARCHAR(500)  NULL,
    is_active    BIT            NOT NULL CONSTRAINT DF___entities_snake___is_active DEFAULT (1),
    created_at   DATETIME       NOT NULL,
    created_by   NVARCHAR(50)   NULL,
    updated_at   DATETIME       NULL,
    updated_by   NVARCHAR(50)   NULL
);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX___entities_snake___name')
CREATE UNIQUE INDEX UX___entities_snake___name
    ON __entities_snake__ (name) WHERE is_active = 1;

IF NOT EXISTS (SELECT 1 FROM system_menus WHERE menu_path = '__route__')
INSERT INTO system_menus (user_access_type_id, menu_name, menu_path, menu_icon, parent_id, is_parent, is_sub_parent, order_by)
SELECT id, '__Entities__', '__route__', 'list', NULL, 0, 0, 100
FROM user_access_types WHERE access_type = 'Administrator';

-- Permission strings for this module are issued by the identity server in the
-- token's `permissions` claim, not stored here:
--   __permission__.view, __permission__.create, __permission__.edit, __permission__.delete
```

- [ ] **Step 2: Write the generator**

`tools/generate-module.mjs`:

```js
#!/usr/bin/env node
/**
 * Scaffolds a module across all four backend layers and the client.
 *
 *   node tools/generate-module.mjs Invoice
 *   node tools/generate-module.mjs Person --plural=People
 *   node tools/generate-module.mjs Shipment --table
 *
 * Writes 14 files, adds a ROUTES entry and a guarded route, and emits one SQL
 * script. No DI registration is written: AddApplication() discovers any
 * Features/*Service with a matching I{Name}Service by convention.
 */
import { existsSync, mkdirSync, readFileSync, readdirSync, writeFileSync } from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { deriveNames } from "./lib/naming.mjs";

const toolsDir = path.dirname(fileURLToPath(import.meta.url));
const root = path.resolve(toolsDir, "..");
const client = path.join(root, "src", "cas.systemtemplate.web.client");

function fail(message) {
  console.error(`\n  ${message}\n`);
  process.exit(1);
}

// ---------- arguments ----------

const args = process.argv.slice(2);
const name = args.find((a) => !a.startsWith("--"));
const pluralArg = args.find((a) => a.startsWith("--plural="));
const withTable = args.includes("--table");

if (!name) {
  fail(
    "Usage: node tools/generate-module.mjs <Entity> [--plural=<Plural>] [--table]\n" +
      "  e.g. node tools/generate-module.mjs Invoice\n" +
      "       node tools/generate-module.mjs Person --plural=People\n" +
      "       node tools/generate-module.mjs Shipment --table",
  );
}

let names;
try {
  names = deriveNames(name, pluralArg?.split("=")[1]);
} catch (error) {
  fail(error.message);
}

// ---------- rendering ----------

function render(text) {
  return text
    .split("__Entities__").join(names.Entities)
    .split("__entities_snake__").join(names.entitiesSnake)
    .split("__entities__").join(names.entities)
    .split("__Entity__").join(names.Entity)
    .split("__entity__").join(names.entity)
    .split("__permission__").join(names.permissionPrefix)
    .split("__route__").join(names.route);
}

function templateDir(kind) {
  const specific = path.join(toolsDir, "templates", `${kind}-table`);
  return withTable && existsSync(specific) ? specific : path.join(toolsDir, "templates", kind);
}

/** Reads a template, preferring the --table override when one exists. */
function readTemplate(kind, ...segments) {
  const override = path.join(toolsDir, "templates", `${kind}-table`, ...segments);
  if (withTable && existsSync(override)) return readFileSync(override, "utf8");
  return readFileSync(path.join(toolsDir, "templates", kind, ...segments), "utf8");
}

function write(absolute, contents) {
  if (existsSync(absolute)) {
    fail(`Refusing to overwrite an existing file:\n    ${path.relative(root, absolute)}`);
  }
  mkdirSync(path.dirname(absolute), { recursive: true });
  writeFileSync(absolute, render(contents));
  written.push(path.relative(root, absolute));
}

const written = [];

// ---------- backend ----------

const backend = [
  ["Domain/__Entity__.cs.tmpl", `src/CAS.SystemTemplate.Domain/Entities/CurrentApplication/Tables/${names.Entity}.cs`],
  ["Infrastructure/__Entity__Configuration.cs.tmpl", `src/CAS.SystemTemplate.Infrastructure/Persistence/Configurations/CurrentApplication/Tables/${names.Entity}Configuration.cs`],
  ["Application/__Entity__Dtos.cs.tmpl", `src/CAS.SystemTemplate.Application/Features/${names.Entities}/${names.Entity}Dtos.cs`],
  ["Application/__Entity__Validators.cs.tmpl", `src/CAS.SystemTemplate.Application/Features/${names.Entities}/${names.Entity}Validators.cs`],
  ["Application/I__Entity__Service.cs.tmpl", `src/CAS.SystemTemplate.Application/Features/${names.Entities}/I${names.Entity}Service.cs`],
  ["Application/__Entity__Service.cs.tmpl", `src/CAS.SystemTemplate.Application/Features/${names.Entities}/${names.Entity}Service.cs`],
  ["WebServer/__Entities__Controller.cs.tmpl", `src/CAS.SystemTemplate.Web.Server/Controllers/${names.Entities}Controller.cs`],
];

for (const [template, target] of backend) {
  write(path.join(root, target), readTemplate("backend", ...template.split("/")));
}

// ---------- client ----------

const clientFiles = [
  ["types.ts.tmpl", `src/features/${names.entities}/types.ts`],
  ["api.ts.tmpl", `src/features/${names.entities}/api.ts`],
  ["queries.ts.tmpl", `src/features/${names.entities}/queries.ts`],
  ["schema.ts.tmpl", `src/features/${names.entities}/schema.ts`],
  ["components/columns.tsx.tmpl", `src/features/${names.entities}/components/columns.tsx`],
  ["components/__Entity__FormDialog.tsx.tmpl", `src/features/${names.entities}/components/${names.Entity}FormDialog.tsx`],
  ["pages/__Entities__Page.tsx.tmpl", `src/features/${names.entities}/pages/${names.Entities}Page.tsx`],
];

for (const [template, target] of clientFiles) {
  write(path.join(client, target), readTemplate("client", ...template.split("/")));
}

// ---------- SQL ----------

const seedDir = path.join(root, "db", "seed");
const existing = readdirSync(seedDir).filter((f) => /^\d{3}_/.test(f));
const nextNumber = String(
  existing.reduce((max, f) => Math.max(max, Number(f.slice(0, 3))), 0) + 1,
).padStart(3, "0");

write(
  path.join(seedDir, `${nextNumber}_${names.entities}.sql`),
  readFileSync(path.join(toolsDir, "templates", "sql", "module.sql.tmpl"), "utf8"),
);

// ---------- router patches ----------

const routesConfigPath = path.join(client, "src/app/routes/routes.config.tsx");
let routesConfig = readFileSync(routesConfigPath, "utf8");
if (routesConfig.includes(`${names.entities}:`)) {
  fail(`ROUTES already has a "${names.entities}" entry. Remove the module first.`);
}
routesConfig = routesConfig.replace(
  /\n\} as const;/,
  `\n  ${names.entities}: "${names.route}",\n} as const;`,
);
writeFileSync(routesConfigPath, routesConfig);

const routerPath = path.join(client, "src/app/routes/router.tsx");
let router = readFileSync(routerPath, "utf8");

const importLine = `import ${names.Entities}Page from "@features/${names.entities}/pages/${names.Entities}Page";\n`;
router = router.replace(/(import [^\n]*routes\.config[^\n]*\n)/, `$1${importLine}`);

const routeBlock =
  `            {\n` +
  `              element: <PermissionGuard permission="${names.permissionPrefix}.view" />,\n` +
  `              children: [{ path: ROUTES.${names.entities}, element: <${names.Entities}Page /> }],\n` +
  `            },\n`;
router = router.replace(/(\n\s*\]\,\n\s*\}\,\n\s*\]\,\n\s*\}\,\n\s*\]\,)/, (match) => `\n${routeBlock}${match.slice(1)}`);

writeFileSync(routerPath, router);

// ---------- report ----------

console.log(`
  Generated ${names.Entities}${withTable ? " (server-side table)" : ""}

${written.map((f) => `    ${f}`).join("\n")}
    src/.../routes.config.tsx  (ROUTES.${names.entities})
    src/.../router.tsx         (guarded route)

  Next:
    1. Run db/seed/${nextNumber}_${names.entities}.sql against your application database
    2. Have ${names.permissionPrefix}.view/create/edit/delete issued by the identity server
    3. dotnet build && cd src/cas.systemtemplate.web.client && npm run typecheck
`);
```

**The two router patches are the fragile part of this script.** Before writing them, open `src/cas.systemtemplate.web.client/src/app/routes/router.tsx` and confirm the regexes match its actual shape. If the closing-bracket regex does not match reliably, replace it with a sentinel comment approach: add `{/* generate-module inserts routes above this line */}` to `router.tsx` once, and have the generator split on that string instead. **A sentinel is the better design if there is any doubt** — say which you chose and why in your report.

- [ ] **Step 3: Add the npm script**

In `src/cas.systemtemplate.web.client/package.json`:

```json
"create:module": "node ../../tools/generate-module.mjs"
```

- [ ] **Step 4: Verify — generate, build, remove by hand**

```powershell
# from the repository root, on a clean tree
node tools/generate-module.mjs Invoice
```

Expected: the summary lists 15 files (14 + SQL) plus the two edits. Then:

```powershell
dotnet build CAS.SystemTemplate.Web.sln
cd src/cas.systemtemplate.web.client
npm run typecheck
npm run lint
cd ../..
```

Expected: all clean. That is the real proof — generated code compiling against the current shared machinery.

```powershell
(Get-Content src/cas.systemtemplate.web.client/src/features/invoices/pages/InvoicesPage.tsx).Count
```
Expected: **≤ 100**.

Also generate an irregular plural and confirm the names:

```powershell
node tools/generate-module.mjs Person --plural=People
Get-ChildItem src/cas.systemtemplate.web.client/src/features/people
```

Then revert both by hand, since `remove-module` does not exist yet:

```powershell
git checkout .; git clean -fd src db
git status --short
```
Expected: clean tree.

- [ ] **Step 5: Commit**

```bash
git add tools/generate-module.mjs tools/templates/sql src/cas.systemtemplate.web.client/package.json
git commit -m "feat(tools): add both-sides module generator"
```

---

### Task 6: The `--table` variant

**Files:**
- Create: `tools/templates/backend-table/Application/I__Entity__Service.cs.tmpl`, `tools/templates/backend-table/Application/__Entity__Service.cs.tmpl`, `tools/templates/backend-table/WebServer/__Entities__Controller.cs.tmpl`, `tools/templates/client-table/pages/__Entities__Page.tsx.tmpl`, `tools/templates/client-table/components/columns.tsx.tmpl`

**Interfaces:**
- Consumes: Task 5's `readTemplate`, which already prefers a `-table` override when one exists — so this task adds files only, and changes no generator code.
- Produces: the server-side-table shape, derived from the **Items** module.

- [ ] **Step 1: Derive the three backend overrides from Items**

From `src/CAS.SystemTemplate.Application/Features/Items/`, with names replaced and Item's foreign key, enum, `unitPrice` and `quantity` **removed** — the `--table` variant differs from the simple one only in *how the list is fetched*, not in the entity's fields.

`backend-table/Application/I__Entity__Service.cs.tmpl` — replace `GetAllAsync` with:

```csharp
	Task<ApiResponse<DataTableResponse<__Entity__Dto>>> GetTableAsync(
		DataTableRequest request, CancellationToken ct = default);
```

keeping `GetByIdAsync`, `GetDropDownAsync`, `CreateAsync`, `UpdateAsync`, `DeleteAsync` exactly as the simple template has them.

`backend-table/Application/__Entity__Service.cs.tmpl` — the simple service with `GetAllAsync` replaced by, and `IDataTableBuilder` added to the constructor:

```csharp
public sealed class __Entity__Service(
	IUnitOfWork unitOfWork,
	IQueryExecutor executor,
	IDataTableBuilder dataTable) : I__Entity__Service
{
	private IGenericRepository<__Entity__> Repository => unitOfWork.Repository<__Entity__>();

	/// <summary>Server-owned. These names reach Dynamic LINQ, so they never come from the client.
	/// SearchableColumns may name string columns only — see docs/CONVENTIONS.md.</summary>
	private static readonly DataTableOptions TableOptions = new()
	{
		DefaultSortColumn = "Name",
		SortableColumns = ["Name", "IsActive", "CreatedAt"],
		SearchableColumns = ["Name", "Description"]
	};

	public async Task<ApiResponse<DataTableResponse<__Entity__Dto>>> GetTableAsync(
		DataTableRequest request, CancellationToken ct = default)
	{
		var result = await dataTable.BuildAsync<__Entity__, __Entity__Dto>(
			Repository.Query(), request, TableOptions, ct);

		return ApiResponses.Ok(result);
	}
```

`backend-table/WebServer/__Entities__Controller.cs.tmpl` — the simple controller with the `GetAll` action replaced by:

```csharp
	[HttpPost("table")]
	[HasPermission("__permission__.view")]
	public async Task<ActionResult<ApiResponse<DataTableResponse<__Entity__Dto>>>> GetTable(
		[FromBody] DataTableRequest request, CancellationToken ct) =>
		Ok(await service.GetTableAsync(request, ct));
```

- [ ] **Step 2: Derive the two client overrides from Items**

`client-table/pages/__Entities__Page.tsx.tmpl` — from `ItemsPage.tsx`, names replaced, using `useDataTable` + `useTable` + `sortKeyFor`, and `data?.recordsFiltered ?? 0` as the table's `total`. It must stay ≤ 100 lines after rendering.

`client-table/components/columns.tsx.tmpl` — the simple columns file plus the exported sort-key map:

```tsx
/** Maps a column id to the server's SortableColumns entry. A column absent from
 *  this map renders unsortable by design — the server rejects unknown sort
 *  columns and falls back silently, so a control that did nothing would be worse. */
export const __ENTITY___SORT_KEYS: Record<string, string> = {
  name: "Name",
  isActive: "IsActive",
};
```

**Placeholder note:** `__ENTITY___SORT_KEYS` needs an upper-snake form. Add `entityUpperSnake` to `deriveNames` in `tools/lib/naming.mjs` (`toSnake(Entity).toUpperCase()` → `INVOICE`), add a `__ENTITY_UPPER__` replacement to the generator's `render`, extend the self-check with an assertion for it, and use `__ENTITY_UPPER___SORT_KEYS` in this template.

- [ ] **Step 3: Verify both shapes**

```powershell
node tools/generate-module.mjs Shipment --table
dotnet build CAS.SystemTemplate.Web.sln
cd src/cas.systemtemplate.web.client; npm run typecheck; npm run lint; cd ../..
(Get-Content src/cas.systemtemplate.web.client/src/features/shipments/pages/ShipmentsPage.tsx).Count
```

Expected: build and typecheck clean, page ≤ 100 lines. Confirm the generated controller has `[HttpPost("table")]` and no `[HttpGet]` list action:

```powershell
Select-String -Path src/CAS.SystemTemplate.Web.Server/Controllers/ShipmentsController.cs -Pattern 'HttpPost\("table"\)|HttpGet\]'
```

Then generate a simple one alongside and confirm the two differ as intended:

```powershell
node tools/generate-module.mjs Depot
Select-String -Path src/CAS.SystemTemplate.Web.Server/Controllers/DepotsController.cs -Pattern 'HttpGet\]'
```
Expected: the simple one has `[HttpGet]`, the table one does not.

Revert: `git checkout .; git clean -fd src db`.

- [ ] **Step 4: Commit**

```bash
git add tools/templates/backend-table tools/templates/client-table tools/lib/naming.mjs tools/lib/naming.selfcheck.mjs tools/generate-module.mjs
git commit -m "feat(tools): add server-side table module variant"
```

---

### Task 7: `remove-module.mjs`

**Files:**
- Create: `tools/remove-module.mjs`
- Modify: `src/cas.systemtemplate.web.client/package.json` (add `delete:module`)

**Interfaces:**
- Consumes: Task 1's `deriveNames`, Task 5's output paths.
- Produces: `node tools/remove-module.mjs <Entity> [--plural=<Plural>] [--force]`. Task 8's conformance check calls it to clean up.

- [ ] **Step 1: Write the script**

`tools/remove-module.mjs`:

```js
#!/usr/bin/env node
/**
 * Reverses generate-module.mjs.
 *
 *   node tools/remove-module.mjs Invoice
 *   node tools/remove-module.mjs Invoice --force   (skip the confirmation)
 *
 * Lists everything it will delete before deleting anything. The SQL script is
 * reported but NOT deleted — it may already have been run against a database,
 * and dropping the file would not drop the table.
 */
import { execFileSync } from "node:child_process";
import { existsSync, readdirSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { createInterface } from "node:readline/promises";
import { deriveNames } from "./lib/naming.mjs";

const toolsDir = path.dirname(fileURLToPath(import.meta.url));
const root = path.resolve(toolsDir, "..");
const client = path.join(root, "src", "cas.systemtemplate.web.client");

function fail(message) {
  console.error(`\n  ${message}\n`);
  process.exit(1);
}

const args = process.argv.slice(2);
const name = args.find((a) => !a.startsWith("--"));
const force = args.includes("--force");
if (!name) fail("Usage: node tools/remove-module.mjs <Entity> [--plural=<Plural>] [--force]");

let names;
try {
  names = deriveNames(name, args.find((a) => a.startsWith("--plural="))?.split("=")[1]);
} catch (error) {
  fail(error.message);
}

const targets = [
  `src/CAS.SystemTemplate.Domain/Entities/CurrentApplication/Tables/${names.Entity}.cs`,
  `src/CAS.SystemTemplate.Infrastructure/Persistence/Configurations/CurrentApplication/Tables/${names.Entity}Configuration.cs`,
  `src/CAS.SystemTemplate.Application/Features/${names.Entities}`,
  `src/CAS.SystemTemplate.Web.Server/Controllers/${names.Entities}Controller.cs`,
  `src/cas.systemtemplate.web.client/src/features/${names.entities}`,
].filter((relative) => existsSync(path.join(root, relative)));

const seedDir = path.join(root, "db", "seed");
const seedFile = readdirSync(seedDir).find((f) => f.endsWith(`_${names.entities}.sql`));

if (targets.length === 0) {
  fail(`No files found for module "${names.Entity}". Nothing to remove.`);
}

console.log(`\n  Will delete:\n${targets.map((t) => `    ${t}`).join("\n")}`);
console.log(`\n  Will edit:\n    src/.../routes.config.tsx\n    src/.../router.tsx`);
if (seedFile) {
  console.log(
    `\n  Will NOT delete (it may already have run against a database):\n    db/seed/${seedFile}`,
  );
}

if (!force) {
  const rl = createInterface({ input: process.stdin, output: process.stdout });
  const answer = await rl.question(`\n  Type "${names.Entity}" to confirm: `);
  rl.close();
  if (answer.trim() !== names.Entity) fail("Cancelled.");
}

for (const relative of targets) {
  rmSync(path.join(root, relative), { recursive: true, force: true });
}

const routesConfigPath = path.join(client, "src/app/routes/routes.config.tsx");
writeFileSync(
  routesConfigPath,
  readFileSync(routesConfigPath, "utf8")
    .split("\n")
    .filter((line) => !line.trim().startsWith(`${names.entities}:`))
    .join("\n"),
);

const routerPath = path.join(client, "src/app/routes/router.tsx");
const router = readFileSync(routerPath, "utf8");
const withoutImport = router
  .split("\n")
  .filter((line) => !line.includes(`@features/${names.entities}/pages/`))
  .join("\n");
const blockPattern = new RegExp(
  `\\s*\\{\\s*\\n\\s*element: <PermissionGuard permission="${names.permissionPrefix}\\.view" />,\\s*\\n[^}]*?\\n\\s*\\},`,
  "m",
);
writeFileSync(routerPath, withoutImport.replace(blockPattern, ""));

console.log(`\n  Removed ${names.Entities}.\n  Review with: git status\n`);
```

- [ ] **Step 2: Add the npm script**

```json
"delete:module": "node ../../tools/remove-module.mjs"
```

- [ ] **Step 3: Verify the round trip**

On a clean tree:

```powershell
node tools/generate-module.mjs Invoice
dotnet build CAS.SystemTemplate.Web.sln
node tools/remove-module.mjs Invoice --force
git status --porcelain
```

Expected: after removal, `git status --porcelain` shows **only** the untracked `db/seed/0NN_invoices.sql` — every other file and both router edits reverted exactly. Delete that one file by hand and confirm a fully clean tree.

Then confirm the build still succeeds after removal:

```powershell
dotnet build CAS.SystemTemplate.Web.sln
cd src/cas.systemtemplate.web.client; npm run typecheck; cd ../..
```
Expected: clean — proving the router edits were reversed correctly rather than leaving a dangling import.

Also verify the confirmation guard: run without `--force` and type the wrong word; it must cancel and delete nothing.

- [ ] **Step 4: Commit**

```bash
git add tools/remove-module.mjs src/cas.systemtemplate.web.client/package.json
git commit -m "feat(tools): add module removal script"
```

---

### Task 8: `verify-templates.mjs` — the anti-drift check

**Files:**
- Create: `tools/verify-templates.mjs`
- Modify: `src/cas.systemtemplate.web.client/package.json` (add `verify:templates`)

**Interfaces:**
- Consumes: Tasks 5 and 7's scripts.
- Produces: `node tools/verify-templates.mjs` — the command that fails when the templates stop matching the machinery they generate against.

- [ ] **Step 1: Understand what this actually guarantees, and what it does not**

A byte-exact diff of a generated module against the real Categories module is **not** achievable and this script does not attempt one: Categories legitimately carries domain specifics a generic template must not have.

What it does guarantee, which is the drift that killed the reference project's generator: **generated code still compiles against the current shared machinery.** If someone changes `createCrudApi`'s signature, renames `IQueryExecutor`, or alters `DataTableOptions`, the generated module stops building and this check fails loudly. It also asserts a handful of conventions that a compiler cannot see.

- [ ] **Step 2: Write the script**

`tools/verify-templates.mjs`:

```js
#!/usr/bin/env node
/**
 * Proves the module templates still produce code that compiles against the
 * current shared machinery, then removes every trace.
 *
 *   node tools/verify-templates.mjs
 *
 * Refuses to run on a dirty tree: it generates and deletes files, and must never
 * be able to destroy uncommitted work.
 */
import { execFileSync } from "node:child_process";
import { existsSync, readFileSync, rmSync } from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const toolsDir = path.dirname(fileURLToPath(import.meta.url));
const root = path.resolve(toolsDir, "..");
const client = path.join(root, "src", "cas.systemtemplate.web.client");

const PROBE = "TemplateProbe";
const probes = "templateprobes";

let failures = 0;
function check(label, condition, detail = "") {
  if (condition) {
    console.log(`  ok    ${label}`);
  } else {
    console.error(`  FAIL  ${label}${detail ? `\n        ${detail}` : ""}`);
    failures += 1;
  }
}

function run(command, args, cwd = root) {
  return execFileSync(command, args, { cwd, encoding: "utf8", stdio: "pipe" });
}

if (run("git", ["status", "--porcelain"]).trim() !== "") {
  console.error("\n  Working tree is dirty. Commit or stash first — this script generates and deletes files.\n");
  process.exit(1);
}

function cleanup() {
  try {
    run("node", [path.join(toolsDir, "remove-module.mjs"), PROBE, "--force"]);
  } catch {
    /* removal is best-effort; the git reset below is the real guarantee */
  }
  run("git", ["checkout", "--", "."]);
  run("git", ["clean", "-fdq", "src", "db"]);
}

try {
  console.log(`\n  Generating probe module "${PROBE}"…\n`);
  run("node", [path.join(toolsDir, "generate-module.mjs"), PROBE]);

  // The check that matters: does generated code compile against today's machinery?
  try {
    run("dotnet", ["build", path.join(root, "CAS.SystemTemplate.Web.sln"), "--nologo"]);
    check("generated backend compiles", true);
  } catch (error) {
    check("generated backend compiles", false, String(error.stdout ?? error.message).slice(-1500));
  }

  try {
    run("npm", ["run", "typecheck"], client);
    check("generated client type-checks", true);
  } catch (error) {
    check("generated client type-checks", false, String(error.stdout ?? error.message).slice(-1500));
  }

  // Conventions a compiler cannot see.
  const controller = readFileSync(
    path.join(root, `src/CAS.SystemTemplate.Web.Server/Controllers/${PROBE}sController.cs`),
    "utf8",
  );
  check("controller has no try/catch", !/\btry\b/.test(controller));
  check("controller declares permissions", controller.includes(`HasPermission("templateProbe.view")`.replace("templateProbe", "templateProbe")) || /HasPermission\("[a-z]/.test(controller));

  const service = readFileSync(
    path.join(root, `src/CAS.SystemTemplate.Application/Features/${PROBE}s/${PROBE}Service.cs`),
    "utf8",
  );
  check("service uses the generic repository", service.includes("unitOfWork.Repository<"));
  check("service sets no timestamps", !/CreatedAt\s*=|UpdatedAt\s*=/.test(service));
  check("service uses no direct clock", !/DateTime\.(Now|UtcNow)/.test(service));

  const api = readFileSync(path.join(client, `src/features/${probes}/api.ts`), "utf8");
  check("client api uses the factory", api.includes("createCrudApi<"));

  const queries = readFileSync(path.join(client, `src/features/${probes}/queries.ts`), "utf8");
  check("client queries use the factory", queries.includes("createCrudQueries<"));

  const page = readFileSync(path.join(client, `src/features/${probes}/pages/${PROBE}sPage.tsx`), "utf8");
  const lineCount = page.split("\n").length;
  check(`page is ${lineCount} lines (<= 100)`, lineCount <= 100);
  check("page does not unwrap the envelope", !page.includes("data.data"));

  const configuration = readFileSync(
    path.join(root, `src/CAS.SystemTemplate.Infrastructure/Persistence/Configurations/CurrentApplication/Tables/${PROBE}Configuration.cs`),
    "utf8",
  );
  check("configuration avoids HasDefaultValue on IsActive", !configuration.includes("HasDefaultValue"));
  check("unique index is scoped to active rows", configuration.includes("HasFilter"));
} finally {
  console.log("\n  Cleaning up…");
  cleanup();
  const dirty = run("git", ["status", "--porcelain"]).trim();
  check("tree is clean after cleanup", dirty === "", dirty);
}

if (failures > 0) {
  console.error(`\n  ${failures} template conformance failure(s).\n`);
  process.exit(1);
}
console.log("\n  Templates conform to the current machinery.\n");
```

**Note on the permission assertion:** `deriveNames("TemplateProbe").permissionPrefix` is `templateProbe`, so the generated attribute reads `HasPermission("templateProbe.view")`. Simplify that `check` call to assert exactly that string rather than the convoluted expression above — the version written here is deliberately awkward and you should replace it with the direct comparison when you implement it.

- [ ] **Step 3: Add the npm script and verify**

```json
"verify:templates": "node ../../tools/verify-templates.mjs"
```

```powershell
# on a clean tree
node tools/verify-templates.mjs
git status --porcelain
```

Expected: every line reads `ok`, the final message is `Templates conform to the current machinery.`, exit code 0, and the tree is clean afterwards.

Then prove it actually catches drift — this is the check's whole purpose:

```powershell
# temporarily break the machinery the templates depend on
# (rename createCrudApi's export in src/.../shared/api/crudFactory.ts)
node tools/verify-templates.mjs
```
Expected: **exit code 1** with `FAIL generated client type-checks`. Revert the change with `git checkout .` and re-run to confirm it passes again. Report both outcomes.

Also confirm the dirty-tree guard: touch a file and run it; it must refuse.

- [ ] **Step 4: Commit**

```bash
git add tools/verify-templates.mjs src/cas.systemtemplate.web.client/package.json
git commit -m "feat(tools): add template conformance check"
```

---

### Task 9: Documentation

**Files:**
- Create: `docs/ADDING-A-MODULE.md`
- Modify: `README.md`, `docs/CONVENTIONS.md`, `src/cas.systemtemplate.web.client/README.md`

**Interfaces:**
- Consumes: everything above.
- Produces: the documentation that makes the tooling discoverable, and the final state of the template.

- [ ] **Step 1: Write `docs/ADDING-A-MODULE.md`**

Cover, in this order: the one command (`node tools/generate-module.mjs Invoice`, and `--table` for server-side paging, and `--plural` for irregulars); what the 14 files are and which layer each belongs to; what the generator does **not** do (run the SQL, get permissions issued by the identity server, add fields beyond `Name`/`Description`/`IsActive`); how to add a field (entity → configuration → DTO → validator → schema → form field → column, in that order, and why that order); and how to remove a module. State plainly that permission strings must be issued by the identity server before the module's endpoints will answer anything but 403.

- [ ] **Step 2: Update the root `README.md`**

Add a **Creating a new system from this template** section naming `node tools/init-project.mjs CAS.Payroll.Web`, what it rewrites, that it deletes itself and `docs/superpowers/`, and that it must run on a clean tree. Add a **Tooling** section listing all four scripts with one line each, and point at `docs/ADDING-A-MODULE.md`.

- [ ] **Step 3: Update `docs/CONVENTIONS.md`**

Add a short **Generated modules** section stating: the generator is the default way to add a module; `tools/templates/` is the source of truth for a module's shape; **a change to a convention means changing the templates too, and `verify:templates` is what catches the omission**; and that the templates deliberately generate only `Name`/`Description`/`IsActive` because a generator that guesses an entity's fields produces code a developer must delete.

- [ ] **Step 4: Update the client `README.md`**

Replace the hand-written "adding a module" walkthrough with a pointer to the generator and `docs/ADDING-A-MODULE.md`, keeping the file list for readers who want to know what gets written.

- [ ] **Step 5: Verify**

```powershell
node tools/lib/naming.selfcheck.mjs
node tools/verify-templates.mjs
dotnet build CAS.SystemTemplate.Web.sln
cd src/cas.systemtemplate.web.client; npm run typecheck; npm run lint; npm run build; cd ../..
git status --porcelain
```

Expected: all clean, tree clean. Then read `docs/ADDING-A-MODULE.md` once as though you had never seen this repository, and confirm you could add a module from it alone. Name anything you could not.

- [ ] **Step 6: Commit**

```bash
git add docs README.md src/cas.systemtemplate.web.client/README.md
git commit -m "docs: add module walkthrough and tooling documentation"
```

---

## Self-Review

**Spec coverage.** Spec §10's three scripts map to Tasks 2, 5 and 7; `tools/templates/` to Tasks 3, 4 and 6; `db/seed/` module SQL to Task 5; `docs/ADDING-A-MODULE.md` to Task 9. The spec's anti-drift claim — "the templates *are* the reference module's files" — is implemented as Task 8's conformance check rather than literally, and the plan says why: a byte-exact diff is impossible because the reference modules carry domain specifics a generic template must not have, while compilation against the live machinery catches the drift that actually matters.

**Two corrections to the spec, recorded rather than silently applied.** §10 says the generator emits "the DI registration line" — it must not: `AddApplication()` registers services by convention, so a generated registration would be dead code. And §10 describes `init-project.mjs` rewriting `launchSettings.json` ports; this plan leaves the ports alone, because two projects on one machine need *different* ports and the script cannot know what is free — the README tells the developer to change them if they collide.

**Gap accepted deliberately.** The generator produces a three-field entity (`Name`, `Description`, `IsActive`). It does not accept a field list. A generator that guesses at an entity's shape produces code the developer deletes, and the field-adding order is documented in Task 9 instead. Recorded here rather than left to be discovered.

**Placeholder scan.** No TBD, no "similar to Task N". Every code step carries its code; every template that is a derivation names its source file and the exhaustive list of changes. Two steps deliberately flag their own fragility for the implementer to resolve and report — the router-patching regexes in Task 5 (with a sentinel-comment alternative offered) and the awkward permission assertion in Task 8 (with the direct replacement stated).

**Type consistency.** `deriveNames`, `pluralize`, `toSnake`, and the fields `Entity`/`entity`/`Entities`/`entities`/`entitiesSnake`/`route`/`permissionPrefix` are spelled identically in Task 1 and in every consumer. Task 6 adds `entityUpperSnake` and says so in the step that needs it, including the self-check and generator updates that must accompany it. The placeholder set `__Entity__`, `__entity__`, `__Entities__`, `__entities__`, `__entities_snake__`, `__permission__`, `__route__` is identical across Tasks 3, 4, 5 and 6, and `render()` replaces the longest first so `__Entities__` cannot be shadowed by `__Entity__`.
