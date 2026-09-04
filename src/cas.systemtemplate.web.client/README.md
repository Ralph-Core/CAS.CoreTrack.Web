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
    layouts/       AuthLayout, DashboardLayout, Header, Sidebar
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
    lib/            cn, jwt, storage
    types/          api.types.ts (hand-written) / api.generated.ts (generated)
```

## Adding a module

Copy `src/features/categories/` — it is the smaller of the two reference modules
(client-side list rather than server-side paging) and therefore the faster template to
adapt. A module is seven files:

1. **`types.ts`** — the DTO and request shapes, hand-written to match the server
   (header comment explains why).
2. **`api.ts`** — one line: `createCrudApi<TDto, TCreate, TUpdate>("resource")`.
3. **`queries.ts`** — one call: `createCrudQueries("resource", api)`, giving you typed
   `useList`/`useDetail`/`useDropDown`/`useTable`/`useCreate`/`useUpdate`/`useRemove`
   hooks with cache invalidation already wired.
4. **`schema.ts`** — a `yup` schema mirroring the server's FluentValidation rules, for
   immediate feedback only (the server validates regardless).
5. **`components/columns.tsx`** + **`components/<Entity>FormDialog.tsx`** — table
   columns and the create/edit dialog, built from `<DataTable>`, `<FormDialog>`, and the
   field components in `shared/components/common/fields/`.
6. **`pages/<Entity>Page.tsx`** — composes `PageHeader` + `DataTable` + the form dialog
   + `ConfirmDialog`. Keep it under 100 lines; if it grows past that, the extra logic
   belongs in `components/` or a hook, not the page.

If the list needs server-side paging/sorting/search instead of a client-side filter,
copy `src/features/items/` instead — it additionally uses `useDataTable` and a
`sortKeyFor` map from column id to the server's `SortableColumns` entries.

See `docs/CONVENTIONS.md`'s "Client conventions" section for the rules both modules
follow and why.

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

`next-themes` is a dependency here only because the shadcn-generated `sonner.tsx` toast
component imports its `useTheme`. There is no `<ThemeProvider>` in this template — it
was dropped as YAGNI since nothing reads a theme — so `useTheme` falls back to
`"system"`, which is correct behaviour for toasts but leaves `next-themes` an unused
dependency until a future module adds an actual theme toggle.

## Testing

This project ships no test suite. That is a deliberate decision by the project owner,
not an oversight — do not add one unprompted.
