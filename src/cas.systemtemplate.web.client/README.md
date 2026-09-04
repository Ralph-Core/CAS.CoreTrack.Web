# CAS System Template — Client

The React + TypeScript client of the CAS System Template. It is a reusable starting
point: `features/categories` and `features/items` are reference modules, not product
features to keep — copy their shape when you add a real one and delete them when the
template graduates into an actual project.

## Prerequisites

- Node 20+
- The .NET API (`src/CAS.SystemTemplate.Web.Server`) if you want to run against the
  real backend instead of mocks. See "Running modes" below.

## Install

```
npm install
```

**TypeScript is pinned to `^5.9`, not 6.** TypeScript 6 violates the peer-dependency
ranges of `openapi-typescript` and `typescript-eslint` as installed here, which forces
`--legacy-peer-deps` on every install. A template whose `npm install` fails without a
flag is broken for every project generated from it — do not "helpfully" upgrade it.
React 19 and Vite 8 are current and are not similarly constrained.

## Configuration

Copy `.env.example` to `.env` and choose one of two modes:

**Mocked (no backend):**

```
VITE_ENABLE_MOCKS=true
```

MSW serves fixtures from `src/mocks/`. Nothing else needs to be running. This is the
fastest way to work on UI in isolation, but it verifies composition and wiring only —
not the real contract. See `docs/RUNTIME-ACCEPTANCE.md`'s "Client" section for the
checks that require the real API.

**Real API:**

Leave `VITE_ENABLE_MOCKS` unset (or `false`), and run the .NET server on port 7013
(`dotnet run --project src/CAS.SystemTemplate.Web.Server`). `vite.config.ts` proxies
`/api` to `https://localhost:7013`, so `VITE_API_URL` can stay empty (same-origin).
`VITE_IDENTITY_URL` points sign-in redirects at the identity server.

Mocking is dev-only and gated behind `import.meta.env.DEV && VITE_ENABLE_MOCKS ===
"true"` in `src/main.tsx` — a production build cannot ship a fake API even if the env
var leaks into it, because `import.meta.env.DEV` is `false` in that build.

### Which env file wins

Vite loads `.env.[mode]` **after** `.env`, and `.env.[mode].local` after that — later
files win. That precedence is why this template tracks **no** `.env.development`: a
committed one setting `VITE_ENABLE_MOCKS=true` overrides whatever you put in `.env`, so
the "Real API" mode above and `docs/RUNTIME-ACCEPTANCE.md`'s client checklist would both
run entirely against MSW while looking, from the terminal, exactly like a real-API run.

| File | Tracked? | What it is for |
| --- | --- | --- |
| `.env.example` | yes | The template to copy. Never read by Vite. |
| `.env` | no (`.gitignore`) | Your settings. This is the file both modes above mean. |
| `.env.development.local` | no (`*.local`) | Optional local override for `npm run dev` only. Create it with `VITE_ENABLE_MOCKS=true` to get mocks out of the box without editing `.env`. |
| `.env.development` | no — **ignored on purpose** | Do not create one. It would override `.env` for every developer, not just you. |

**If your checkout predates this change**, `.env.development` may still be on disk and
still tracked in your index. Delete it — `git rm --cached
src/cas.systemtemplate.web.client/.env.development` and remove the file — or every
"real API" run you do is silently a mocked one.

### Mock permission roles

`MOCK_TOKEN` (`src/mocks/fixtures.ts`) normally carries all eight permission strings,
which means the client's permission-*denial* code never runs in a mocked session. Set
`VITE_MOCK_ROLE=readonly` (in `.env.development.local` or `.env`) to seed the reduced
fixture token instead — it carries `category.view` only:

- `/categories` renders, with its New / edit / deactivate controls hidden — `<Can>`'s
  fallback branch (`src/shared/components/common/Can.tsx`).
- `/items` renders "You do not have permission to view this page." instead of the page —
  `PermissionGuard`'s message branch (`src/app/routes/PermissionGuard.tsx`).
- `POST /api/categories` answers 403 with the server's envelope
  (`{ isSuccess: false, message: "Missing permission 'category.create'." }`), so the
  403 path is reachable from the devtools console even though no button offers it. Add
  `"item.view"` to `MOCK_ROLE_PERMISSIONS.readonly` if you would rather have both pages
  render read-only.

Changing `VITE_MOCK_ROLE` takes effect on the next reload: `main.tsx` replaces a stored
fixture token whose permissions no longer match the selected role, and leaves any
non-fixture token alone.

The remaining denial path, `httpClient`'s 401 → `clearToken()` → identity redirect, has
no mock handler by design — trigger it by putting an expired or garbage token in
`localStorage`'s `accessToken` and reloading.

## Commands

```
npm run dev            # start the Vite dev server on :5173
npm run build           # tsc -b, then vite build
npm run typecheck       # tsc --noEmit
npm run lint            # eslint . --max-warnings 0
npm run gen:api-types   # regenerate src/shared/types/api.generated.ts from the live API
```

### `npm run gen:api-types`

```
openapi-typescript https://localhost:7013/swagger/v1/swagger.json -o src/shared/types/api.generated.ts
```

This requires the .NET API running with a reachable database — the OpenAPI document is
generated at runtime from the live controllers, not from a static file. Until you run
it, `src/shared/types/api.types.ts` and both feature `types.ts` files
(`src/features/categories/types.ts`, `src/features/items/types.ts`) are **hand-written
to match the server's DTOs exactly** — each carries a header comment saying so. Treat
any disagreement between a hand-written type and the generated output as a bug in the
hand-written file, not the other way around.

## Folder layout

```
src/
  app/
    layouts/        DashboardLayout, Header, Sidebar
    providers/      AppProviders, AuthProvider, MenuProvider, QueryProvider
    routes/         AuthGuard, PermissionGuard, router, routes.config
  features/
    categories/     reference module — client-side list
    items/          reference module — server-side DataTable
  mocks/            MSW handlers and fixtures (dev-only)
  shared/
    api/            httpClient (the response-unwrapping interceptor), crudFactory, queryFactory
    components/
      common/        Can, ConfirmDialog, DataTable, FormDialog, PageHeader, fields/
      ui/             shadcn CLI output — generated, not authored (see below)
    config/         API base URLs and routes
    hooks/          useDataTable, useDebounce, useDisclosure, usePermission
    lib/            cn, jwt, storage, applyServerErrors
    types/          api.types.ts (hand-written) / api.generated.ts (generated)
```

## Adding a module

Don't copy `src/features/categories/` or `src/features/items/` by hand — run the
generator from the repository root instead:

```
node tools/generate-module.mjs Invoice
```

(or `npm run create:module -- Invoice` from this directory). It writes the client
side of a module as seven files under `src/features/<entities>/`, alongside the
matching backend files and one SQL script, and patches the router:

1. **`types.ts`** — the DTO and request shapes, hand-written to match the server
   (header comment explains why).
2. **`api.ts`** — one line: `createCrudApi<TDto, TCreate, TUpdate>("resource")`.
3. **`queries.ts`** — one call: `createCrudQueries("resource", api)`, giving you typed
   `useList`/`useDetail`/`useDropDown`/`useTable`/`useCreate`/`useUpdate`/`useRemove`
   hooks with cache invalidation already wired.
4. **`schema.ts`** — a `yup` schema mirroring the server's FluentValidation rules, for
   immediate feedback only (the server validates regardless).
5. **`components/columns.tsx`** — the table's `ColumnDef` list, including the
   Active/Inactive badge that makes a soft delete visible (both reference modules have
   one; a module without it looks like deactivating does nothing).
6. **`components/<Entity>FormDialog.tsx`** — the create/edit dialog, built from
   `<FormDialog>` and the field components in `shared/components/common/fields/`, with
   `applyServerErrors` for the server's 400 path.
7. **`pages/<Entity>Page.tsx`** — composes `PageHeader` + `DataTable` + the form dialog
   + `ConfirmDialog`. Kept to 100 lines or fewer; if it grows past that, the extra
   logic belongs in `components/` or a hook, not the page.

Pass `--table` instead of the default shape for server-side paging/sorting/search —
what `src/features/items/` does, with `useDataTable` and a `sortKeyFor` map from
column id to the server's `SortableColumns` entries — rather than a client-side
filter over the full list, what `src/features/categories/` does.

See `docs/ADDING-A-MODULE.md` at the repository root for the full walkthrough — what
the generator does not do (run the SQL, get permissions issued, register anything in
DI), and how to add a field beyond the generated `Name`/`Description`/`IsActive`. See
`docs/CONVENTIONS.md`'s "Client conventions" section for the rules both reference
modules follow and why.

## shadcn/ui components

`src/shared/components/ui/` holds output from the shadcn CLI. **This project does not
author or maintain those files** — `eslint.config.js` ignores the directory, and any
hand edit is silently overwritten the next time a component is regenerated. If you need
to change one, either accept the CLI's default and adjust around it, or regenerate with
different options; do not patch the generated file in place.

**The CLI is pinned to `shadcn@3.8.5`.** Run:

```
npx shadcn@3.8.5 add <component>
```

not `npx shadcn@latest`. CLI v4.20.1 replaced the classic style/base-colour setup flow
this project was configured with (`components.json`'s `style: "new-york"`, `baseColor:
"slate"`) with a preset system that cannot answer to this project's existing setup —
running the latest CLI against an already-initialized v3-style project produces a
different flow and components that may not match the installed set.

`components.json` defines five aliases: `components`, `utils`, and `ui` (the three the
project plan called for), plus `lib` (`@shared/lib`) and `hooks` (`@shared/hooks`).
The latter two are CLI defaults that were left in place rather than removed — they
point at real, already-existing directories and are harmless, but nobody deliberately
chose them for this project. Worth knowing before a future `shadcn add` writes a
generated hook into `shared/hooks/` unprompted.

### The generated set is a starter palette

`card.tsx`, `checkbox.tsx`, and `dropdown-menu.tsx` are generated but imported by
nothing. That is deliberate: they are the pieces a first real module reaches for
soonest (a summary card, a bulk-select column, a row action menu), and having them
already generated and already matching `components.json`'s style keeps the first
module's diff about the module. **Do not delete them as dead code.** Everything else
under `ui/` is in use. When you need one that is not here, add it on demand:
`npx shadcn@3.8.5 add <component>`.

There is no `<ThemeProvider>` and no `sonner.tsx` wrapper: `AppProviders.tsx` renders
`<Toaster>` from the `sonner` package directly, so the generated wrapper — and the
`next-themes` dependency it was the only importer of — were both removed. If a future
module adds a real theme toggle, regenerate the wrapper then.

## Deliberately unused

A template carries a little slack that a product does not. These are known-unused and
are not oversights — a `depcheck` or "remove dead exports" sweep that deletes them is
removing something the next module was meant to find already there.

- **`zustand` and `date-fns`** are on the project's dependency baseline but imported by
  nothing yet. Both reference modules keep all their state in TanStack Query and
  component `useState`, and neither formats a date beyond echoing the server's string —
  so neither dependency has found its first caller. They stay because the baseline is
  what generated projects inherit, and adding a store or a date format later should not
  be a dependency decision.
- **`useDataTable`'s `onPageSizeChange`** (`src/shared/hooks/useDataTable.ts`) is
  returned but unused: `DataTable` currently renders a fixed page size. It is the hook's
  API surface, not the reference module's.
- **`usePermission`'s `hasAny`** (`src/shared/hooks/usePermission.ts`) is likewise
  exported but uncalled — both reference modules gate on exactly one permission at a
  time. A screen reachable by either of two permissions is the case it exists for.
- **`card.tsx`, `checkbox.tsx`, `dropdown-menu.tsx`** under
  `src/shared/components/ui/` — see "The generated set is a starter palette" above.

## Testing

This project ships no test suite. That is a deliberate decision by the project owner,
not an oversight — do not add one unprompted.
