# CAS System Template — Client Implementation Plan (Plan 2 of 3)

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build the TypeScript React client of the CAS System Template — the app shell, the shared DRY machinery, and Categories + Items feature modules — such that a CRUD list page is **≤ 100 lines** and a new module needs no hand-written HTTP, cache, table, or dialog code.

**Architecture:** Vite + React 18 + TypeScript, organised as `app/` (shell: providers, routes, layouts), `features/<name>/` (vertical slices), and `shared/` (the machinery every feature composes). Server state lives in TanStack Query and is reached only through two factories — `createCrudApi` and `createCrudQueries` — so a feature declares its resource and gets typed hooks with cache invalidation already wired. MSW mock handlers let the whole client run, render, and be clicked through with no backend at all.

**Tech Stack:** React 19.2.8, Vite 8.2.2, TypeScript 6.0.2, ESLint 10, Tailwind + shadcn/ui (Radix), TanStack Query 5, TanStack Table 8, react-hook-form + yup, axios, zustand (UI state only), lucide-react, date-fns, sonner, MSW 2.

**Spec:** `docs/superpowers/specs/2026-09-03-cas-system-template-design.md` — section 8 is the client design; sections 2 and 5 bind the whole template.

**Backend:** Plan 1 is complete and merged into branch `feat/backend-foundation` (17 commits). This plan consumes the API it built. **Plan 3** (generators, `init-project`, docs) follows.

---

## Global Constraints

- **Language: TypeScript.** No `.jsx`. `strict: true`. No `any` in committed code — if a type is genuinely unknown use `unknown` and narrow.
- **Path aliases:** `@app/*`, `@features/*`, `@shared/*` → `src/app/*`, `src/features/*`, `src/shared/*`. Configure in **both** `tsconfig.json` and `vite.config.ts` — they must agree, or the editor and the bundler disagree.
- **Client folder:** `src/cas.systemtemplate.web.client/` (lowercase, beside the four .NET projects).
- **Dependency baseline — do not add anything outside this list without a recorded reason:** react, react-dom, react-router-dom, @tanstack/react-query, @tanstack/react-table, react-hook-form, @hookform/resolvers, yup, axios, zustand, tailwindcss, the radix primitives shadcn pulls in, class-variance-authority, clsx, tailwind-merge, lucide-react, date-fns, sonner. Dev: vite, @vitejs/plugin-react, typescript, eslint, msw, openapi-typescript.
- **Explicitly excluded** (the spec's anti-sprawl list): MUI, emotion, styled-components, Formik, react-query v3, jotai, CKEditor, EditorJS, Quill, FullCalendar, Leaflet, webcam/QR, jsPDF, ExcelJS, docx, firebase, auth0, socket.io-client.
- **Every endpoint returns `ApiResponse<T>`.** One response interceptor unwraps it; no component or hook reaches into `res.data.data`.
- **Permission strings are `<module>.<action>`, lowercase, singular module** — the exact same literals the server uses: `category.view|create|edit|delete`, `item.view|create|edit|delete`.
- **Template tokens `init-project` will rewrite:** package name `cas-systemtemplate-web-client`, Vite `base` `/cas/systemtemplate/`, PWA/app title `CAS System Template`.
- **API base URL** comes from `import.meta.env.VITE_API_URL`; the dev server proxies `/api` to `https://localhost:7013` (the port in `src/CAS.SystemTemplate.Web.Server/Properties/launchSettings.json`).
- **Identity server:** `https://system.onecoredevit.com/cas/services/identity_server`; the client never mints tokens, it only reads the one in `localStorage.accessToken`.

---

## The API contract this client consumes

Read verbatim from the built backend. **Two serialization details govern every type below:**

1. `DefaultIgnoreCondition = WhenWritingNull` — **null properties are omitted from the JSON entirely**, so every nullable field is optional in TypeScript (`description?: string | null`), not merely `| null`.
2. `ItemStatus` has no string-enum converter, so it serializes as an **integer**: `Draft = 1`, `Active = 2`, `Discontinued = 3`.

Property names are camelCase.

```
GET    /api/health                              → ApiResponse<{status,serverTime}>   [anonymous]
GET    /api/authentication/verify_token         → ApiResponse<UserDto>
GET    /api/authentication/user_menus           → ApiResponse<UserSystemMenuDto[]>
GET    /api/authentication/user_menu_paths      → ApiResponse<string[]>
GET    /api/categories                          → ApiResponse<CategoryDto[]>          [category.view]
GET    /api/categories/dropdown                 → ApiResponse<DropDownDto[]>          [category.view]
GET    /api/categories/{id}                     → ApiResponse<CategoryDto>            [category.view]
POST   /api/categories                          → ApiResponse<CategoryDto>            [category.create]
PUT    /api/categories/{id}                     → ApiResponse<CategoryDto>            [category.edit]
DELETE /api/categories/{id}                     → ApiResponse                         [category.delete]
POST   /api/items/table?categoryId=             → ApiResponse<DataTableResponse<ItemDto>>  [item.view]
GET    /api/items/{id}                          → ApiResponse<ItemDto>                [item.view]
POST   /api/items                               → ApiResponse<ItemDto>                [item.create]
PUT    /api/items/{id}                          → ApiResponse<ItemDto>                [item.edit]
DELETE /api/items/{id}                          → ApiResponse                         [item.delete]
```

Error envelope by status: 400 carries `errors` keyed by field; 401 unauthenticated; 403 `"Missing permission 'x.y'."`; 404; 409 conflict; 500 generic message plus a trace reference.

---

## File Structure

```
src/cas.systemtemplate.web.client/
├─ index.html · package.json · tsconfig.json · tsconfig.node.json · vite.config.ts
├─ tailwind.config.js · postcss.config.js · components.json · eslint.config.js · .env.example
└─ src/
   ├─ main.tsx · App.tsx · index.css · vite-env.d.ts
   ├─ app/
   │  ├─ providers/   QueryProvider · ThemeProvider · AuthProvider · MenuProvider · AppProviders
   │  ├─ routes/      router.tsx · routes.config.tsx · AuthGuard · GuestGuard · PermissionGuard
   │  └─ layouts/     DashboardLayout · Sidebar · Header · AuthLayout
   ├─ features/
   │  ├─ categories/  types · api · queries · schema · components/ · pages/
   │  └─ items/       types · api · queries · schema · components/ · pages/
   ├─ shared/
   │  ├─ api/         httpClient.ts · crudFactory.ts · queryFactory.ts
   │  ├─ types/       api.types.ts
   │  ├─ components/ui/      shadcn primitives (generated, not hand-written)
   │  ├─ components/common/  DataTable · FormDialog · ConfirmDialog · PageHeader · Can · fields/
   │  ├─ hooks/       usePermission · useDataTable · useDisclosure · useDebounce
   │  ├─ lib/         cn · jwt · storage · format
   │  └─ config/      api.config.ts
   └─ mocks/          browser.ts · handlers.ts · fixtures.ts
```

---

### Task 1: Scaffold the client project

**Files:** Create the client folder with `package.json`, `tsconfig.json`, `tsconfig.node.json`, `vite.config.ts`, `tailwind.config.js`, `postcss.config.js`, `eslint.config.js`, `index.html`, `.env.example`, `src/main.tsx`, `src/App.tsx`, `src/index.css`, `src/vite-env.d.ts`

**Interfaces:**
- Consumes: nothing.
- Produces: a building Vite + React + TS + Tailwind app with the three path aliases and the `/api` dev proxy that every later task relies on.

- [ ] **Step 1: Scaffold and install**

```powershell
cd C:\Source\New\CAS.SystemTemplate.Web\src
npm create vite@latest cas.systemtemplate.web.client -- --template react-ts
cd cas.systemtemplate.web.client
npm install
npm install react-router-dom@^7 @tanstack/react-query@^5 @tanstack/react-table@^8 react-hook-form@^7 @hookform/resolvers@^5 yup@^1 axios@^1 zustand@^5 class-variance-authority@^0.7 clsx@^2 tailwind-merge@^3 lucide-react@^0.503 date-fns@^3 sonner@^1
npm install -D tailwindcss@^3 postcss@^8 autoprefixer@^10 @types/node msw@^2 openapi-typescript@^7
npx tailwindcss init -p
```

- [ ] **Step 2: Write `vite.config.ts`**

```ts
import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";
import path from "path";

export default defineConfig({
  plugins: [react()],
  base: "/cas/systemtemplate/",
  resolve: {
    alias: {
      "@": path.resolve(__dirname, "src"),
      "@app": path.resolve(__dirname, "src/app"),
      "@features": path.resolve(__dirname, "src/features"),
      "@shared": path.resolve(__dirname, "src/shared"),
    },
  },
  server: {
    port: 5173,
    proxy: {
      "/api": {
        target: "https://localhost:7013",
        changeOrigin: true,
        secure: false, // the .NET dev server uses a self-signed certificate
      },
    },
  },
});
```

- [ ] **Step 3: Set the path aliases in `tsconfig.json`**

Add inside `compilerOptions` (keep everything Vite generated, and confirm `"strict": true` is present):

```json
"baseUrl": ".",
"paths": {
  "@/*": ["src/*"],
  "@app/*": ["src/app/*"],
  "@features/*": ["src/features/*"],
  "@shared/*": ["src/shared/*"]
}
```

- [ ] **Step 4: Configure Tailwind**

`tailwind.config.js`:

```js
/** @type {import('tailwindcss').Config} */
export default {
  darkMode: ["class"],
  content: ["./index.html", "./src/**/*.{ts,tsx}"],
  theme: { extend: {} },
  plugins: [],
};
```

Replace `src/index.css` with the three Tailwind directives only:

```css
@tailwind base;
@tailwind components;
@tailwind utilities;
```

- [ ] **Step 5: Declare the env var type**

`src/vite-env.d.ts`:

```ts
/// <reference types="vite/client" />

interface ImportMetaEnv {
  readonly VITE_API_URL: string;
  readonly VITE_IDENTITY_URL: string;
}

interface ImportMeta {
  readonly env: ImportMetaEnv;
}
```

`.env.example`:

```
# Empty means "same origin" — the Vite dev proxy forwards /api to the .NET server.
VITE_API_URL=
VITE_IDENTITY_URL=https://system.onecoredevit.com/cas/app/auth
```

- [ ] **Step 6: Reduce `App.tsx` to a placeholder**

```tsx
export default function App() {
  return <div className="p-8 text-lg">CAS System Template</div>;
}
```

- [ ] **Step 7: Verify**

```powershell
npx tsc --noEmit
npm run build
```

Expected: `tsc` prints nothing; the build writes `dist/` with no errors. Then confirm the aliases resolve by adding a throwaway `import "@shared/nothing"` — `tsc` must fail with *cannot find module* (proving the alias was parsed, not that the path is wrong) — and remove it again.

- [ ] **Step 8: Commit**

```bash
git add src/cas.systemtemplate.web.client
git commit -m "chore(client): scaffold vite react typescript project"
```

---

### Task 2: API types and the HTTP client

**Files:** Create `src/shared/types/api.types.ts`, `src/shared/lib/storage.ts`, `src/shared/config/api.config.ts`, `src/shared/api/httpClient.ts`

**Interfaces:**
- Consumes: Task 1's aliases.
- Produces: `ApiResponse<T>`, `DataTableRequest`, `DataTableResponse<T>`, `DropDownDto`, `ApiError`, and `request<T>(config)` — the single unwrapping call every later task's API code goes through.

- [ ] **Step 1: Mirror the server contract**

`src/shared/types/api.types.ts`:

```ts
/** Mirrors CAS.SystemTemplate.Application.Common.Models.ApiResponse.
 *  The server omits null properties (DefaultIgnoreCondition.WhenWritingNull),
 *  so `errors` and `data` are optional, not merely nullable. */
export interface ApiResponse<T = void> {
  isSuccess: boolean;
  message: string;
  errors?: Record<string, string[]>;
  data?: T;
}

/** Client-supplied; the server treats every value as untrusted. */
export interface DataTableRequest {
  draw: number;
  start: number;
  length: number;
  search?: string;
  sortColumn?: string;
  sortDirection: "asc" | "desc";
}

export interface DataTableResponse<T> {
  draw: number;
  recordsTotal: number;
  recordsFiltered: number;
  data: T[];
}

export interface DropDownDto {
  id: number;
  name: string;
}
```

- [ ] **Step 2: Token storage**

`src/shared/lib/storage.ts`:

```ts
const TOKEN_KEY = "accessToken";

export function getToken(): string | null {
  try {
    return localStorage.getItem(TOKEN_KEY);
  } catch {
    // Private-browsing modes can throw on access rather than return null.
    return null;
  }
}

export function setToken(token: string): void {
  try {
    localStorage.setItem(TOKEN_KEY, token);
  } catch {
    /* storage unavailable; the session lives only in memory */
  }
}

export function clearToken(): void {
  try {
    localStorage.removeItem(TOKEN_KEY);
  } catch {
    /* nothing to clear */
  }
}
```

- [ ] **Step 3: API config**

`src/shared/config/api.config.ts`:

```ts
export const API_BASE_URL = import.meta.env.VITE_API_URL ?? "";
export const IDENTITY_URL = import.meta.env.VITE_IDENTITY_URL ?? "";

export const API_ROUTES = {
  health: "/api/health",
  auth: {
    verifyToken: "/api/authentication/verify_token",
    userMenus: "/api/authentication/user_menus",
    userMenuPaths: "/api/authentication/user_menu_paths",
  },
} as const;
```

- [ ] **Step 4: The HTTP client**

`src/shared/api/httpClient.ts`:

```ts
import axios, { AxiosError, type AxiosRequestConfig } from "axios";
import { API_BASE_URL, IDENTITY_URL } from "@shared/config/api.config";
import { clearToken, getToken } from "@shared/lib/storage";
import type { ApiResponse } from "@shared/types/api.types";

/** Every failed call surfaces as this, so callers never branch on axios internals. */
export class ApiError extends Error {
  constructor(
    message: string,
    public readonly status: number,
    public readonly errors?: Record<string, string[]>,
  ) {
    super(message);
    this.name = "ApiError";
  }

  /** True when the server returned a field-keyed validation envelope (400). */
  get isValidation(): boolean {
    return this.status === 400 && this.errors !== undefined;
  }
}

const httpClient = axios.create({
  baseURL: API_BASE_URL,
  timeout: 30_000,
  headers: { "Content-Type": "application/json" },
});

httpClient.interceptors.request.use((config) => {
  const token = getToken();
  if (token) config.headers.Authorization = `Bearer ${token}`;
  // Let the browser set the multipart boundary itself.
  if (config.data instanceof FormData) delete config.headers["Content-Type"];
  return config;
});

httpClient.interceptors.response.use(
  (response) => response,
  (error: AxiosError<ApiResponse>) => {
    if (error.response) {
      const body = error.response.data;
      if (error.response.status === 401) {
        clearToken();
        if (IDENTITY_URL) window.location.href = IDENTITY_URL;
      }
      return Promise.reject(
        new ApiError(body?.message || "Request failed", error.response.status, body?.errors),
      );
    }
    return Promise.reject(
      new ApiError(error.request ? "No response from server" : error.message, 0),
    );
  },
);

/**
 * The single place the ApiResponse envelope is opened. Callers receive `T`,
 * never `{ isSuccess, message, data }` — so no component reaches into res.data.data.
 */
export async function request<T>(config: AxiosRequestConfig): Promise<T> {
  const response = await httpClient.request<ApiResponse<T>>(config);
  return response.data.data as T;
}

/** For endpoints that return ApiResponse with no payload (DELETE). */
export async function requestVoid(config: AxiosRequestConfig): Promise<void> {
  await httpClient.request<ApiResponse>(config);
}

export default httpClient;
```

- [ ] **Step 5: Verify**

```powershell
npx tsc --noEmit
```

Expected: no output.

- [ ] **Step 6: Commit**

```bash
git add src/cas.systemtemplate.web.client/src
git commit -m "feat(client): add api contract types and unwrapping http client"
```

---

### Task 3: The CRUD and query factories

**Files:** Create `src/shared/api/crudFactory.ts`, `src/shared/api/queryFactory.ts`

**Interfaces:**
- Consumes: Task 2's `request`, `requestVoid`, `DataTableRequest`, `DataTableResponse<T>`, `DropDownDto`.
- Produces: `createCrudApi<TDto, TCreate, TUpdate>(resource)` returning `CrudApi<TDto, TCreate, TUpdate>`, and `createCrudQueries<TDto, TCreate, TUpdate>(key, api)` returning `{ keys, useList, useDetail, useDropDown, useTable, useCreate, useUpdate, useRemove }`. **These two functions are the reason a feature needs no hand-written HTTP or cache code** — Tasks 11 and 12 consume them.

- [ ] **Step 1: The CRUD API factory**

`src/shared/api/crudFactory.ts`:

```ts
import { request, requestVoid } from "@shared/api/httpClient";
import type { DataTableRequest, DataTableResponse, DropDownDto } from "@shared/types/api.types";

export interface CrudApi<TDto, TCreate, TUpdate> {
  readonly resource: string;
  getAll(): Promise<TDto[]>;
  getById(id: number): Promise<TDto>;
  getDropDown(): Promise<DropDownDto[]>;
  getTable(body: DataTableRequest, params?: Record<string, unknown>): Promise<DataTableResponse<TDto>>;
  create(payload: TCreate): Promise<TDto>;
  update(id: number, payload: TUpdate): Promise<TDto>;
  remove(id: number): Promise<void>;
}

/**
 * One resource name in, a complete typed API surface out.
 * Replaces the ~35-line hand-written api file every feature used to carry.
 * A feature that needs an extra endpoint spreads this and adds it.
 */
export function createCrudApi<TDto, TCreate, TUpdate>(
  resource: string,
): CrudApi<TDto, TCreate, TUpdate> {
  const base = `/api/${resource}`;

  return {
    resource,
    getAll: () => request<TDto[]>({ url: base, method: "GET" }),
    getById: (id) => request<TDto>({ url: `${base}/${id}`, method: "GET" }),
    getDropDown: () => request<DropDownDto[]>({ url: `${base}/dropdown`, method: "GET" }),
    getTable: (body, params) =>
      request<DataTableResponse<TDto>>({ url: `${base}/table`, method: "POST", data: body, params }),
    create: (payload) => request<TDto>({ url: base, method: "POST", data: payload }),
    update: (id, payload) => request<TDto>({ url: `${base}/${id}`, method: "PUT", data: payload }),
    remove: (id) => requestVoid({ url: `${base}/${id}`, method: "DELETE" }),
  };
}
```

- [ ] **Step 2: The query factory**

`src/shared/api/queryFactory.ts`:

```ts
import {
  useMutation,
  useQuery,
  useQueryClient,
  type UseMutationResult,
  type UseQueryResult,
} from "@tanstack/react-query";
import type { CrudApi } from "@shared/api/crudFactory";
import type { ApiError } from "@shared/api/httpClient";
import type { DataTableRequest, DataTableResponse, DropDownDto } from "@shared/types/api.types";

/**
 * Typed TanStack hooks for one resource, with invalidation already wired:
 * every mutation invalidates the resource's whole key space, so a create or
 * delete refreshes lists, tables and dropdowns without the caller remembering to.
 */
export function createCrudQueries<TDto, TCreate, TUpdate>(key: string, api: CrudApi<TDto, TCreate, TUpdate>) {
  const keys = {
    all: [key] as const,
    list: () => [key, "list"] as const,
    detail: (id: number) => [key, "detail", id] as const,
    dropdown: () => [key, "dropdown"] as const,
    table: (body: DataTableRequest, params?: Record<string, unknown>) =>
      [key, "table", body, params ?? {}] as const,
  };

  function useInvalidate() {
    const client = useQueryClient();
    return () => client.invalidateQueries({ queryKey: keys.all });
  }

  return {
    keys,

    useList: (): UseQueryResult<TDto[], ApiError> =>
      useQuery({ queryKey: keys.list(), queryFn: () => api.getAll() }),

    useDetail: (id: number | undefined): UseQueryResult<TDto, ApiError> =>
      useQuery({
        queryKey: keys.detail(id ?? 0),
        queryFn: () => api.getById(id as number),
        enabled: id !== undefined && id > 0,
      }),

    useDropDown: (): UseQueryResult<DropDownDto[], ApiError> =>
      useQuery({ queryKey: keys.dropdown(), queryFn: () => api.getDropDown() }),

    useTable: (
      body: DataTableRequest,
      params?: Record<string, unknown>,
    ): UseQueryResult<DataTableResponse<TDto>, ApiError> =>
      useQuery({
        queryKey: keys.table(body, params),
        queryFn: () => api.getTable(body, params),
        placeholderData: (previous) => previous, // keeps the table on screen while paging
      }),

    useCreate: (): UseMutationResult<TDto, ApiError, TCreate> => {
      const invalidate = useInvalidate();
      return useMutation({ mutationFn: (payload: TCreate) => api.create(payload), onSuccess: invalidate });
    },

    useUpdate: (): UseMutationResult<TDto, ApiError, { id: number; payload: TUpdate }> => {
      const invalidate = useInvalidate();
      return useMutation({
        mutationFn: ({ id, payload }: { id: number; payload: TUpdate }) => api.update(id, payload),
        onSuccess: invalidate,
      });
    },

    useRemove: (): UseMutationResult<void, ApiError, number> => {
      const invalidate = useInvalidate();
      return useMutation({ mutationFn: (id: number) => api.remove(id), onSuccess: invalidate });
    },
  };
}
```

- [ ] **Step 3: Verify**

```powershell
npx tsc --noEmit
```

Expected: no output.

- [ ] **Step 4: Commit**

```bash
git add src/cas.systemtemplate.web.client/src/shared/api
git commit -m "feat(client): add crud api and query factories"
```

---

### Task 4: MSW mocks — the client runs with no backend

**Files:** Create `src/mocks/fixtures.ts`, `src/mocks/handlers.ts`, `src/mocks/browser.ts`; modify `src/main.tsx`; run `npx msw init public/`

**Interfaces:**
- Consumes: Task 2's contract types.
- Produces: a mock API covering every endpoint in the contract table, started only in development, so Tasks 9-13 can be verified by actually rendering. Also produces `MOCK_TOKEN` — a JWT-shaped string whose `permissions` claim carries all eight permission strings, which Task 8's auth code decodes.

- [ ] **Step 1: Initialise the worker**

```powershell
cd C:\Source\New\CAS.SystemTemplate.Web\src\cas.systemtemplate.web.client
npx msw init public/ --save
```

- [ ] **Step 2: Fixtures**

`src/mocks/fixtures.ts`:

```ts
import type { CategoryDto } from "@features/categories/types";
import type { ItemDto } from "@features/items/types";

/** A JWT-shaped token: base64url header.payload.signature. The signature is not
 *  verified anywhere in the client — only the server checks it — so a fixed
 *  placeholder is honest here rather than misleading. */
function encodeSegment(value: object): string {
  return btoa(JSON.stringify(value)).replace(/\+/g, "-").replace(/\//g, "_").replace(/=+$/, "");
}

export const MOCK_PERMISSIONS = [
  "category.view", "category.create", "category.edit", "category.delete",
  "item.view", "item.create", "item.edit", "item.delete",
].join(",");

export const MOCK_TOKEN = [
  encodeSegment({ alg: "RS256", typ: "JWT" }),
  encodeSegment({
    user_id: "1",
    email: "developer@onecoredevit.com",
    permissions: MOCK_PERMISSIONS,
    exp: Math.floor(Date.now() / 1000) + 60 * 60 * 8,
  }),
  "mock-signature-not-verified-by-the-client",
].join(".");

export const mockUser = {
  userId: 1,
  referenceId: 1001,
  firstName: "Template",
  lastName: "Developer",
  email: "developer@onecoredevit.com",
  fullName: "Template Developer",
  departmentId: 1,
  userAccessId: 1,
  accessType: "Administrator",
};

export const mockMenus = [
  { menuId: 1, menuName: "Categories", path: "/categories", icon: "tags", parentId: null, isParent: false, isSubParent: false, subMenus: [] },
  { menuId: 2, menuName: "Items", path: "/items", icon: "package", parentId: null, isParent: false, isSubParent: false, subMenus: [] },
];

export const mockCategories: CategoryDto[] = [
  { id: 1, name: "Stationery", description: "Pens, paper, folders", isActive: true, createdAt: "2026-09-01T09:00:00", updatedAt: null },
  { id: 2, name: "Hardware", description: "Cables and adapters", isActive: true, createdAt: "2026-09-01T09:05:00", updatedAt: null },
  { id: 3, name: "Archived Supplies", isActive: false, createdAt: "2026-08-01T09:00:00", updatedAt: "2026-09-01T10:00:00" },
];

export const mockItems: ItemDto[] = Array.from({ length: 25 }, (_, index) => ({
  id: index + 1,
  name: `Item ${index + 1}`,
  description: index % 3 === 0 ? `Description for item ${index + 1}` : null,
  categoryId: (index % 2) + 1,
  categoryName: index % 2 === 0 ? "Stationery" : "Hardware",
  unitPrice: (index + 1) * 10,
  quantity: index + 1,
  status: ((index % 3) + 1) as 1 | 2 | 3,
  isActive: true,
  createdAt: "2026-09-01T09:00:00",
  updatedAt: null,
}));
```

- [ ] **Step 3: Handlers**

`src/mocks/handlers.ts`:

```ts
import { HttpResponse, http } from "msw";
import type { ApiResponse, DataTableRequest, DataTableResponse } from "@shared/types/api.types";
import type { CategoryDto } from "@features/categories/types";
import type { ItemDto } from "@features/items/types";
import { mockCategories, mockItems, mockMenus, mockUser } from "./fixtures";

function ok<T>(data: T, message = ""): ApiResponse<T> {
  return { isSuccess: true, message, data };
}

function fail(message: string, errors?: Record<string, string[]>) {
  return { isSuccess: false, message, ...(errors ? { errors } : {}) };
}

// Mutable copies so create/update/delete are visible in the running app.
let categories = [...mockCategories];
let items = [...mockItems];
let nextCategoryId = categories.length + 1;
let nextItemId = items.length + 1;

export const handlers = [
  http.get("/api/health", () =>
    HttpResponse.json(ok({ status: "ok", serverTime: new Date().toISOString() }))),

  http.get("/api/authentication/verify_token", () => HttpResponse.json(ok(mockUser))),
  http.get("/api/authentication/user_menus", () => HttpResponse.json(ok(mockMenus))),
  http.get("/api/authentication/user_menu_paths", () =>
    HttpResponse.json(ok(mockMenus.map((m) => m.path)))),

  http.get("/api/categories", () => HttpResponse.json(ok(categories))),

  http.get("/api/categories/dropdown", () =>
    HttpResponse.json(ok(categories.filter((c) => c.isActive).map((c) => ({ id: c.id, name: c.name }))))),

  http.get("/api/categories/:id", ({ params }) => {
    const found = categories.find((c) => c.id === Number(params.id));
    return found
      ? HttpResponse.json(ok(found))
      : HttpResponse.json(fail(`Category with id ${params.id} was not found.`), { status: 404 });
  }),

  http.post("/api/categories", async ({ request }) => {
    const body = (await request.json()) as { name: string; description?: string | null };
    if (!body.name?.trim()) {
      return HttpResponse.json(
        fail("One or more validation errors occurred.", { Name: ["'Name' must not be empty."] }),
        { status: 400 },
      );
    }
    if (categories.some((c) => c.isActive && c.name === body.name)) {
      return HttpResponse.json(fail(`A category named '${body.name}' already exists.`), { status: 409 });
    }
    const created: CategoryDto = {
      id: nextCategoryId++,
      name: body.name,
      description: body.description ?? null,
      isActive: true,
      createdAt: new Date().toISOString(),
      updatedAt: null,
    };
    categories = [...categories, created];
    return HttpResponse.json(ok(created, "Category created."));
  }),

  http.put("/api/categories/:id", async ({ params, request }) => {
    const body = (await request.json()) as { name: string; description?: string | null; isActive: boolean };
    const id = Number(params.id);
    const existing = categories.find((c) => c.id === id);
    if (!existing) return HttpResponse.json(fail(`Category with id ${id} was not found.`), { status: 404 });
    const updated: CategoryDto = { ...existing, ...body, updatedAt: new Date().toISOString() };
    categories = categories.map((c) => (c.id === id ? updated : c));
    return HttpResponse.json(ok(updated, "Category updated."));
  }),

  http.delete("/api/categories/:id", ({ params }) => {
    const id = Number(params.id);
    categories = categories.map((c) => (c.id === id ? { ...c, isActive: false } : c));
    return HttpResponse.json({ isSuccess: true, message: "Category deactivated." });
  }),

  http.post("/api/items/table", async ({ request }) => {
    const body = (await request.json()) as DataTableRequest;
    const url = new URL(request.url);
    const categoryId = url.searchParams.get("categoryId");

    let rows = categoryId ? items.filter((i) => i.categoryId === Number(categoryId)) : items;
    const recordsTotal = rows.length;

    if (body.search) {
      const term = body.search.toLowerCase();
      rows = rows.filter(
        (i) =>
          i.name.toLowerCase().includes(term) ||
          (i.description ?? "").toLowerCase().includes(term) ||
          i.categoryName.toLowerCase().includes(term),
      );
    }
    const recordsFiltered = rows.length;

    const column = (body.sortColumn ?? "Name") as keyof ItemDto;
    rows = [...rows].sort((a, b) => {
      const left = a[column];
      const right = b[column];
      const comparison = left === right ? 0 : (left ?? "") > (right ?? "") ? 1 : -1;
      return body.sortDirection === "desc" ? -comparison : comparison;
    });

    const page = rows.slice(body.start, body.start + body.length);
    const response: DataTableResponse<ItemDto> = {
      draw: body.draw,
      recordsTotal,
      recordsFiltered,
      data: page,
    };
    return HttpResponse.json(ok(response));
  }),

  http.get("/api/items/:id", ({ params }) => {
    const found = items.find((i) => i.id === Number(params.id));
    return found
      ? HttpResponse.json(ok(found))
      : HttpResponse.json(fail(`Item with id ${params.id} was not found.`), { status: 404 });
  }),

  http.post("/api/items", async ({ request }) => {
    const body = (await request.json()) as Omit<ItemDto, "id" | "categoryName" | "isActive" | "createdAt" | "updatedAt">;
    const category = categories.find((c) => c.id === body.categoryId && c.isActive);
    if (!category) {
      return HttpResponse.json(
        fail(`Category ${body.categoryId} does not exist or is inactive.`),
        { status: 409 },
      );
    }
    const created: ItemDto = {
      ...body,
      id: nextItemId++,
      categoryName: category.name,
      isActive: true,
      createdAt: new Date().toISOString(),
      updatedAt: null,
    };
    items = [...items, created];
    return HttpResponse.json(ok(created, "Item created."));
  }),

  http.put("/api/items/:id", async ({ params, request }) => {
    const body = (await request.json()) as Partial<ItemDto>;
    const id = Number(params.id);
    const existing = items.find((i) => i.id === id);
    if (!existing) return HttpResponse.json(fail(`Item with id ${id} was not found.`), { status: 404 });
    const category = categories.find((c) => c.id === (body.categoryId ?? existing.categoryId));
    const updated: ItemDto = {
      ...existing,
      ...body,
      categoryName: category?.name ?? existing.categoryName,
      updatedAt: new Date().toISOString(),
    };
    items = items.map((i) => (i.id === id ? updated : i));
    return HttpResponse.json(ok(updated, "Item updated."));
  }),

  http.delete("/api/items/:id", ({ params }) => {
    const id = Number(params.id);
    items = items.map((i) => (i.id === id ? { ...i, isActive: false } : i));
    return HttpResponse.json({ isSuccess: true, message: "Item deactivated." });
  }),
];
```

- [ ] **Step 4: The worker and its startup**

`src/mocks/browser.ts`:

```ts
import { setupWorker } from "msw/browser";
import { handlers } from "./handlers";

export const worker = setupWorker(...handlers);
```

`src/main.tsx` — wrap the render so mocks start before the app mounts:

```tsx
import React from "react";
import ReactDOM from "react-dom/client";
import App from "./App";
import "./index.css";

async function enableMocking() {
  // Mocks run only in development and only when explicitly switched on,
  // so a production build never ships a fake API.
  if (!import.meta.env.DEV || import.meta.env.VITE_ENABLE_MOCKS !== "true") return;

  const { worker } = await import("./mocks/browser");
  const { MOCK_TOKEN } = await import("./mocks/fixtures");
  const { setToken } = await import("@shared/lib/storage");
  setToken(MOCK_TOKEN);
  await worker.start({ onUnhandledRequest: "bypass" });
}

void enableMocking().then(() => {
  ReactDOM.createRoot(document.getElementById("root")!).render(
    <React.StrictMode>
      <App />
    </React.StrictMode>,
  );
});
```

Add to `.env.example` and create a local `.env.development` containing the same:

```
# Set to true to run the client against MSW fixtures with no backend.
VITE_ENABLE_MOCKS=true
```

Extend `src/vite-env.d.ts`'s `ImportMetaEnv` with `readonly VITE_ENABLE_MOCKS: string;`.

- [ ] **Step 5: Verify**

`src/features/categories/types.ts` and `src/features/items/types.ts` do not exist yet — Tasks 11 and 12 create them. Create **only the type files** now so the mocks compile:

`src/features/categories/types.ts`:

```ts
export interface CategoryDto {
  id: number;
  name: string;
  description?: string | null;
  isActive: boolean;
  createdAt: string;
  updatedAt?: string | null;
}

export interface CreateCategoryRequest {
  name: string;
  description?: string | null;
}

export interface UpdateCategoryRequest {
  name: string;
  description?: string | null;
  isActive: boolean;
}
```

`src/features/items/types.ts`:

```ts
/** Serialized as an integer — the server registers no string-enum converter. */
export const ItemStatus = { Draft: 1, Active: 2, Discontinued: 3 } as const;
export type ItemStatusValue = (typeof ItemStatus)[keyof typeof ItemStatus];

export const ITEM_STATUS_LABELS: Record<ItemStatusValue, string> = {
  1: "Draft",
  2: "Active",
  3: "Discontinued",
};

export interface ItemDto {
  id: number;
  name: string;
  description?: string | null;
  categoryId: number;
  categoryName: string;
  unitPrice: number;
  quantity: number;
  status: ItemStatusValue;
  isActive: boolean;
  createdAt: string;
  updatedAt?: string | null;
}

export interface CreateItemRequest {
  name: string;
  description?: string | null;
  categoryId: number;
  unitPrice: number;
  quantity: number;
  status: ItemStatusValue;
}

export interface UpdateItemRequest extends CreateItemRequest {
  isActive: boolean;
}
```

Then:

```powershell
npx tsc --noEmit
npm run dev
```

Expected: `tsc` silent. With the dev server running, open `http://localhost:5173/cas/systemtemplate/`, open the browser console, and run:

```js
await (await fetch("/api/categories")).json()
```

Expected: `{isSuccess: true, message: "", data: [ ... 3 categories ... ]}` — proving the worker intercepts and the envelope shape matches the server's.

- [ ] **Step 6: Commit**

```bash
git add src/cas.systemtemplate.web.client
git commit -m "feat(client): add msw mock api and feature dto types"
```

---

### Task 5: shadcn primitives and the `cn` helper

**Files:** Create `src/shared/lib/cn.ts`, `components.json`; generate `src/shared/components/ui/*`

**Interfaces:**
- Consumes: Task 1's Tailwind config and aliases.
- Produces: the Radix-backed primitives (`Button`, `Input`, `Label`, `Dialog`, `Table`, `Select`, `Checkbox`, `Badge`, `DropdownMenu`, `Card`, `Skeleton`, `Sonner`) that Tasks 6-12 compose. These are **generated by the shadcn CLI, not hand-written** — do not transcribe them.

- [ ] **Step 1: The class-merge helper**

`src/shared/lib/cn.ts`:

```ts
import { type ClassValue, clsx } from "clsx";
import { twMerge } from "tailwind-merge";

/** Merges conditional classes and resolves Tailwind conflicts (last wins). */
export function cn(...inputs: ClassValue[]): string {
  return twMerge(clsx(inputs));
}
```

- [ ] **Step 2: Initialise shadcn**

```powershell
cd C:\Source\New\CAS.SystemTemplate.Web\src\cas.systemtemplate.web.client
npx shadcn@latest init
```

Answer: style **default**, base colour **slate**, CSS variables **yes**. Then set `components.json`'s aliases so generated files land under `@shared`:

```json
{
  "aliases": {
    "components": "@shared/components",
    "utils": "@shared/lib/cn",
    "ui": "@shared/components/ui"
  }
}
```

- [ ] **Step 3: Add the primitives**

```powershell
npx shadcn@latest add button input label textarea dialog table select checkbox badge dropdown-menu card skeleton sonner
```

- [ ] **Step 4: Verify**

```powershell
npx tsc --noEmit
npm run build
```

Expected: both clean, and `src/shared/components/ui/` contains the twelve component files.

- [ ] **Step 5: Commit**

```bash
git add src/cas.systemtemplate.web.client
git commit -m "feat(client): add shadcn ui primitives and cn helper"
```

---

### Task 6: Auth — JWT decoding, permissions, and the `<Can>` gate

**Files:** Create `src/shared/lib/jwt.ts`, `src/shared/hooks/usePermission.ts`, `src/shared/components/common/Can.tsx`, `src/app/providers/AuthProvider.tsx`

**Interfaces:**
- Consumes: Task 2's `getToken`/`clearToken`, `request`; Task 5's primitives.
- Produces: `decodeToken(token)`, `isTokenValid(token)`, `useAuth()` → `{ user, isLoading, isAuthenticated, permissions }`, `usePermission()` → `{ has(permission), hasAny(...), permissions }`, and `<Can permission="category.create">`. Tasks 7-12 gate UI on these.

- [ ] **Step 1: JWT decoding**

`src/shared/lib/jwt.ts`:

```ts
export interface TokenClaims {
  user_id?: string;
  email?: string;
  /** Comma-separated — the server splits on "," in CurrentUser.cs. */
  permissions?: string;
  exp?: number;
}

/** Decodes without verifying. Signature verification is the server's job;
 *  the client only reads claims to decide what to render. */
export function decodeToken(token: string): TokenClaims | null {
  try {
    const payload = token.split(".")[1];
    if (!payload) return null;
    const base64 = payload.replace(/-/g, "+").replace(/_/g, "/");
    const json = decodeURIComponent(
      atob(base64)
        .split("")
        .map((c) => `%${`00${c.charCodeAt(0).toString(16)}`.slice(-2)}`)
        .join(""),
    );
    return JSON.parse(json) as TokenClaims;
  } catch {
    return null;
  }
}

export function isTokenValid(token: string | null): boolean {
  if (!token) return false;
  const claims = decodeToken(token);
  if (!claims?.exp) return false;
  return claims.exp * 1000 > Date.now();
}

export function permissionsFrom(token: string | null): string[] {
  if (!token) return [];
  const raw = decodeToken(token)?.permissions;
  if (!raw) return [];
  return raw
    .split(",")
    .map((entry) => entry.trim())
    .filter(Boolean);
}
```

- [ ] **Step 2: The auth provider**

`src/app/providers/AuthProvider.tsx`:

```tsx
import { createContext, useContext, useMemo, type ReactNode } from "react";
import { useQuery } from "@tanstack/react-query";
import { request } from "@shared/api/httpClient";
import { API_ROUTES, IDENTITY_URL } from "@shared/config/api.config";
import { getToken } from "@shared/lib/storage";
import { isTokenValid, permissionsFrom } from "@shared/lib/jwt";

export interface CurrentUser {
  userId: number;
  referenceId: number;
  firstName?: string | null;
  lastName?: string | null;
  email: string;
  fullName: string;
  departmentId: number;
  userAccessId: number;
  accessType: string;
}

interface AuthContextValue {
  user: CurrentUser | undefined;
  permissions: string[];
  isAuthenticated: boolean;
  isLoading: boolean;
}

const AuthContext = createContext<AuthContextValue | undefined>(undefined);

export function AuthProvider({ children }: { children: ReactNode }) {
  const token = getToken();
  const tokenValid = isTokenValid(token);

  const { data: user, isLoading } = useQuery({
    queryKey: ["auth", "verify"],
    queryFn: () => request<CurrentUser>({ url: API_ROUTES.auth.verifyToken, method: "GET" }),
    enabled: tokenValid,
    retry: false,
    staleTime: Infinity,
  });

  const value = useMemo<AuthContextValue>(
    () => ({
      user,
      permissions: permissionsFrom(token),
      isAuthenticated: tokenValid && user !== undefined,
      isLoading: tokenValid && isLoading,
    }),
    [user, token, tokenValid, isLoading],
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth(): AuthContextValue {
  const context = useContext(AuthContext);
  if (!context) throw new Error("useAuth must be used inside <AuthProvider>.");
  return context;
}

export function redirectToIdentityServer(): void {
  if (IDENTITY_URL) window.location.href = IDENTITY_URL;
}
```

- [ ] **Step 3: The permission hook and gate**

`src/shared/hooks/usePermission.ts`:

```ts
import { useCallback } from "react";
import { useAuth } from "@app/providers/AuthProvider";

/**
 * Mirrors the server's [HasPermission] attribute. The same string must appear
 * on both sides — if they drift, the element renders but every call it makes 403s.
 */
export function usePermission() {
  const { permissions } = useAuth();

  const has = useCallback(
    (permission: string) => permissions.some((p) => p.toLowerCase() === permission.toLowerCase()),
    [permissions],
  );

  const hasAny = useCallback(
    (...candidates: string[]) => candidates.some((candidate) => has(candidate)),
    [has],
  );

  return { permissions, has, hasAny };
}
```

`src/shared/components/common/Can.tsx`:

```tsx
import type { ReactNode } from "react";
import { usePermission } from "@shared/hooks/usePermission";

interface CanProps {
  permission: string;
  children: ReactNode;
  fallback?: ReactNode;
}

/** Renders children only when the token carries `permission`. */
export function Can({ permission, children, fallback = null }: CanProps) {
  const { has } = usePermission();
  return <>{has(permission) ? children : fallback}</>;
}
```

- [ ] **Step 4: Verify**

```powershell
npx tsc --noEmit
```

Expected: no output. The rendered behaviour is verified in Task 10, once the providers are composed.

- [ ] **Step 5: Commit**

```bash
git add src/cas.systemtemplate.web.client/src
git commit -m "feat(client): add jwt decoding, auth provider, and permission gate"
```

---

### Task 7: Shared UI machinery — PageHeader, ConfirmDialog, FormDialog, RHF fields

**Files:** Create `src/shared/hooks/useDisclosure.ts`, `src/shared/components/common/PageHeader.tsx`, `ConfirmDialog.tsx`, `FormDialog.tsx`, `fields/TextField.tsx`, `fields/TextAreaField.tsx`, `fields/SelectField.tsx`, `fields/NumberField.tsx`, `fields/index.ts`

**Interfaces:**
- Consumes: Task 5's primitives, Task 6's `Can`.
- Produces: `useDisclosure<T>()` → `{ isOpen, data, open(data?), close }`; `<PageHeader title action>`; `<ConfirmDialog>`; `<FormDialog form onSubmit>`; and four RHF-bound field components. Tasks 11 and 12 compose exactly these — **this is what keeps a feature's dialog code from being re-written per module.**

- [ ] **Step 1: The disclosure hook**

`src/shared/hooks/useDisclosure.ts`:

```ts
import { useCallback, useState } from "react";

export interface Disclosure<T> {
  isOpen: boolean;
  data: T | undefined;
  open: (data?: T) => void;
  close: () => void;
}

/** Open/close plus the row being edited — `open()` with no argument means "create". */
export function useDisclosure<T = undefined>(): Disclosure<T> {
  const [isOpen, setIsOpen] = useState(false);
  const [data, setData] = useState<T | undefined>(undefined);

  const open = useCallback((value?: T) => {
    setData(value);
    setIsOpen(true);
  }, []);

  const close = useCallback(() => {
    setIsOpen(false);
    // Keep `data` until the dialog's exit animation finishes, so fields do not blank out mid-close.
    setTimeout(() => setData(undefined), 150);
  }, []);

  return { isOpen, data, open, close };
}
```

- [ ] **Step 2: PageHeader**

`src/shared/components/common/PageHeader.tsx`:

```tsx
import type { ReactNode } from "react";

interface PageHeaderProps {
  title: string;
  description?: string;
  action?: ReactNode;
}

export function PageHeader({ title, description, action }: PageHeaderProps) {
  return (
    <div className="flex items-start justify-between gap-4 pb-4">
      <div>
        <h1 className="text-2xl font-semibold tracking-tight">{title}</h1>
        {description ? <p className="text-sm text-muted-foreground">{description}</p> : null}
      </div>
      {action}
    </div>
  );
}
```

- [ ] **Step 3: ConfirmDialog**

`src/shared/components/common/ConfirmDialog.tsx`:

```tsx
import { Button } from "@shared/components/ui/button";
import {
  Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle,
} from "@shared/components/ui/dialog";

interface ConfirmDialogProps {
  open: boolean;
  title: string;
  description: string;
  confirmLabel?: string;
  isPending?: boolean;
  onConfirm: () => void;
  onCancel: () => void;
}

export function ConfirmDialog({
  open, title, description, confirmLabel = "Confirm", isPending = false, onConfirm, onCancel,
}: ConfirmDialogProps) {
  return (
    <Dialog open={open} onOpenChange={(next) => !next && onCancel()}>
      <DialogContent className="sm:max-w-md">
        <DialogHeader>
          <DialogTitle>{title}</DialogTitle>
          <DialogDescription>{description}</DialogDescription>
        </DialogHeader>
        <DialogFooter>
          <Button variant="outline" onClick={onCancel} disabled={isPending}>Cancel</Button>
          <Button variant="destructive" onClick={onConfirm} disabled={isPending}>
            {isPending ? "Working…" : confirmLabel}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
```

- [ ] **Step 4: FormDialog**

`src/shared/components/common/FormDialog.tsx`:

```tsx
import type { ReactNode } from "react";
import { FormProvider, type UseFormReturn } from "react-hook-form";
import { Button } from "@shared/components/ui/button";
import {
  Dialog, DialogContent, DialogFooter, DialogHeader, DialogTitle,
} from "@shared/components/ui/dialog";

interface FormDialogProps<TValues extends Record<string, unknown>> {
  open: boolean;
  title: string;
  form: UseFormReturn<TValues>;
  submitLabel?: string;
  children: ReactNode;
  onSubmit: (values: TValues) => void | Promise<void>;
  onClose: () => void;
}

/**
 * One dialog shell for every create/edit form: header, form context, footer,
 * pending state. A feature supplies the fields and the submit handler, nothing else.
 */
export function FormDialog<TValues extends Record<string, unknown>>({
  open, title, form, submitLabel = "Save", children, onSubmit, onClose,
}: FormDialogProps<TValues>) {
  const { handleSubmit, formState } = form;

  return (
    <Dialog open={open} onOpenChange={(next) => !next && onClose()}>
      <DialogContent className="sm:max-w-lg">
        <DialogHeader>
          <DialogTitle>{title}</DialogTitle>
        </DialogHeader>
        <FormProvider {...form}>
          <form onSubmit={handleSubmit(onSubmit)} className="space-y-4" noValidate>
            {children}
            <DialogFooter>
              <Button type="button" variant="outline" onClick={onClose} disabled={formState.isSubmitting}>
                Cancel
              </Button>
              <Button type="submit" disabled={formState.isSubmitting}>
                {formState.isSubmitting ? "Saving…" : submitLabel}
              </Button>
            </DialogFooter>
          </form>
        </FormProvider>
      </DialogContent>
    </Dialog>
  );
}
```

- [ ] **Step 5: The field wrappers**

`src/shared/components/common/fields/TextField.tsx`:

```tsx
import { useFormContext } from "react-hook-form";
import { Input } from "@shared/components/ui/input";
import { Label } from "@shared/components/ui/label";

interface TextFieldProps {
  name: string;
  label: string;
  placeholder?: string;
  type?: "text" | "email" | "password";
}

export function TextField({ name, label, placeholder, type = "text" }: TextFieldProps) {
  const { register, formState } = useFormContext();
  const error = formState.errors[name]?.message as string | undefined;

  return (
    <div className="space-y-1.5">
      <Label htmlFor={name}>{label}</Label>
      <Input id={name} type={type} placeholder={placeholder} {...register(name)} />
      {error ? <p className="text-sm text-destructive">{error}</p> : null}
    </div>
  );
}
```

`fields/NumberField.tsx` — identical shape, but registers with `valueAsNumber` so yup receives a number rather than a string:

```tsx
import { useFormContext } from "react-hook-form";
import { Input } from "@shared/components/ui/input";
import { Label } from "@shared/components/ui/label";

interface NumberFieldProps {
  name: string;
  label: string;
  step?: string;
}

export function NumberField({ name, label, step = "1" }: NumberFieldProps) {
  const { register, formState } = useFormContext();
  const error = formState.errors[name]?.message as string | undefined;

  return (
    <div className="space-y-1.5">
      <Label htmlFor={name}>{label}</Label>
      <Input id={name} type="number" step={step} {...register(name, { valueAsNumber: true })} />
      {error ? <p className="text-sm text-destructive">{error}</p> : null}
    </div>
  );
}
```

`fields/TextAreaField.tsx`:

```tsx
import { useFormContext } from "react-hook-form";
import { Label } from "@shared/components/ui/label";
import { Textarea } from "@shared/components/ui/textarea";

interface TextAreaFieldProps {
  name: string;
  label: string;
  rows?: number;
}

export function TextAreaField({ name, label, rows = 3 }: TextAreaFieldProps) {
  const { register, formState } = useFormContext();
  const error = formState.errors[name]?.message as string | undefined;

  return (
    <div className="space-y-1.5">
      <Label htmlFor={name}>{label}</Label>
      <Textarea id={name} rows={rows} {...register(name)} />
      {error ? <p className="text-sm text-destructive">{error}</p> : null}
    </div>
  );
}
```

`fields/SelectField.tsx` — Radix Select is not a native input, so it binds through `Controller`:

```tsx
import { Controller, useFormContext } from "react-hook-form";
import { Label } from "@shared/components/ui/label";
import {
  Select, SelectContent, SelectItem, SelectTrigger, SelectValue,
} from "@shared/components/ui/select";

export interface SelectOption {
  value: number | string;
  label: string;
}

interface SelectFieldProps {
  name: string;
  label: string;
  options: SelectOption[];
  placeholder?: string;
  /** Radix Select works in strings; set this when the form value is numeric. */
  numeric?: boolean;
}

export function SelectField({ name, label, options, placeholder = "Select…", numeric = false }: SelectFieldProps) {
  const { control, formState } = useFormContext();
  const error = formState.errors[name]?.message as string | undefined;

  return (
    <div className="space-y-1.5">
      <Label htmlFor={name}>{label}</Label>
      <Controller
        control={control}
        name={name}
        render={({ field }) => (
          <Select
            value={field.value === undefined || field.value === null ? "" : String(field.value)}
            onValueChange={(value) => field.onChange(numeric ? Number(value) : value)}
          >
            <SelectTrigger id={name}>
              <SelectValue placeholder={placeholder} />
            </SelectTrigger>
            <SelectContent>
              {options.map((option) => (
                <SelectItem key={option.value} value={String(option.value)}>
                  {option.label}
                </SelectItem>
              ))}
            </SelectContent>
          </Select>
        )}
      />
      {error ? <p className="text-sm text-destructive">{error}</p> : null}
    </div>
  );
}
```

`fields/index.ts`:

```ts
export { TextField } from "./TextField";
export { TextAreaField } from "./TextAreaField";
export { NumberField } from "./NumberField";
export { SelectField, type SelectOption } from "./SelectField";
```

- [ ] **Step 6: Verify**

```powershell
npx tsc --noEmit
npm run build
```

Expected: both clean.

- [ ] **Step 7: Commit**

```bash
git add src/cas.systemtemplate.web.client/src/shared
git commit -m "feat(client): add page header, dialogs, and rhf field wrappers"
```

---

### Task 8: DataTable and useDataTable

**Files:** Create `src/shared/hooks/useDebounce.ts`, `src/shared/hooks/useDataTable.ts`, `src/shared/components/common/DataTable.tsx`

**Interfaces:**
- Consumes: Task 2's `DataTableRequest`/`DataTableResponse<T>`, Task 5's `Table` primitives.
- Produces: `useDataTable(options)` → `{ request, page, pageSize, sortColumn, sortDirection, search, setSearch, onSort, onPageChange, onPageSizeChange }`, and `<DataTable<TData> columns data isLoading total ... />`. **Server-side paging, sorting and searching live here once**; Task 12 wires Items to it and no future module re-implements it.

- [ ] **Step 1: Debounce**

`src/shared/hooks/useDebounce.ts`:

```ts
import { useEffect, useState } from "react";

/** Delays a fast-changing value so a search box does not fire a request per keystroke. */
export function useDebounce<T>(value: T, delayMs = 350): T {
  const [debounced, setDebounced] = useState(value);

  useEffect(() => {
    const timer = setTimeout(() => setDebounced(value), delayMs);
    return () => clearTimeout(timer);
  }, [value, delayMs]);

  return debounced;
}
```

- [ ] **Step 2: The table state hook**

`src/shared/hooks/useDataTable.ts`:

```ts
import { useMemo, useState } from "react";
import { useDebounce } from "@shared/hooks/useDebounce";
import type { DataTableRequest } from "@shared/types/api.types";

interface UseDataTableOptions {
  /** Must be one of the server's SortableColumns for that resource. */
  defaultSort: string;
  defaultDirection?: "asc" | "desc";
  defaultPageSize?: number;
}

export function useDataTable({
  defaultSort,
  defaultDirection = "asc",
  defaultPageSize = 10,
}: UseDataTableOptions) {
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(defaultPageSize);
  const [sortColumn, setSortColumn] = useState(defaultSort);
  const [sortDirection, setSortDirection] = useState<"asc" | "desc">(defaultDirection);
  const [search, setSearch] = useState("");
  const debouncedSearch = useDebounce(search);

  function onSort(column: string) {
    if (column === sortColumn) {
      setSortDirection((current) => (current === "asc" ? "desc" : "asc"));
ețe    } else {
      setSortColumn(column);
      setSortDirection("asc");
    }
    setPage(1);
  }

  function onPageSizeChange(size: number) {
    setPageSize(size);
    setPage(1);
  }

  const request = useMemo<DataTableRequest>(
    () => ({
      draw: 1,
      start: (page - 1) * pageSize,
      length: pageSize,
      search: debouncedSearch || undefined,
      sortColumn,
      sortDirection,
    }),
    [page, pageSize, debouncedSearch, sortColumn, sortDirection],
  );

  return {
    request,
    page,
    pageSize,
    sortColumn,
    sortDirection,
    search,
    setSearch,
    onSort,
    onPageChange: setPage,
    onPageSizeChange,
  };
}
```

**Note for the implementer:** the snippet above contains a deliberate typo marker (`ețe`) on the `else` line — a stray character that will not compile. Delete it; the line is simply `} else {`. It is here so a transcription that does not actually build gets caught.

- [ ] **Step 3: The table component**

`src/shared/components/common/DataTable.tsx`:

```tsx
import { flexRender, getCoreRowModel, useReactTable, type ColumnDef } from "@tanstack/react-table";
import { ArrowDown, ArrowUp, ChevronsUpDown } from "lucide-react";
import { Button } from "@shared/components/ui/button";
import { Input } from "@shared/components/ui/input";
import { Skeleton } from "@shared/components/ui/skeleton";
import {
  Table, TableBody, TableCell, TableHead, TableHeader, TableRow,
} from "@shared/components/ui/table";

interface DataTableProps<TData> {
  columns: ColumnDef<TData, unknown>[];
  data: TData[];
  isLoading: boolean;
  /** recordsFiltered from the server — what the pager counts. */
  total: number;
  page: number;
  pageSize: number;
  sortColumn: string;
  sortDirection: "asc" | "desc";
  search: string;
  /** Maps a column id to the server-side sortable column name. */
  sortKeyFor?: (columnId: string) => string | undefined;
  onSearchChange: (value: string) => void;
  onSort: (column: string) => void;
  onPageChange: (page: number) => void;
  emptyMessage?: string;
}

/**
 * Server-side table. It never sorts or filters rows itself — it renders the page
 * the server returned and reports intent upward, so the pager cannot disagree
 * with the row count the way a client-side table silently does.
 */
export function DataTable<TData>({
  columns, data, isLoading, total, page, pageSize,
  sortColumn, sortDirection, search, sortKeyFor,
  onSearchChange, onSort, onPageChange,
  emptyMessage = "No records found.",
}: DataTableProps<TData>) {
  const table = useReactTable({ data, columns, getCoreRowModel: getCoreRowModel(), manualPagination: true, manualSorting: true, manualFiltering: true, pageCount: Math.ceil(total / pageSize) });

  const from = total === 0 ? 0 : (page - 1) * pageSize + 1;
  const to = Math.min(page * pageSize, total);
  const lastPage = Math.max(1, Math.ceil(total / pageSize));

  return (
    <div className="space-y-3">
      <Input
        value={search}
        onChange={(event) => onSearchChange(event.target.value)}
        placeholder="Search…"
        className="max-w-xs"
      />

      <div className="rounded-md border">
        <Table>
          <TableHeader>
            {table.getHeaderGroups().map((headerGroup) => (
              <TableRow key={headerGroup.id}>
                {headerGroup.headers.map((header) => {
                  const key = sortKeyFor?.(header.column.id);
                  const active = key !== undefined && key === sortColumn;
                  return (
                    <TableHead key={header.id}>
                      {key ? (
                        <button
                          type="button"
                          className="inline-flex items-center gap-1 font-medium"
                          onClick={() => onSort(key)}
                        >
                          {flexRender(header.column.columnDef.header, header.getContext())}
                          {!active ? <ChevronsUpDown className="h-3.5 w-3.5 opacity-50" />
                            : sortDirection === "asc" ? <ArrowUp className="h-3.5 w-3.5" />
                            : <ArrowDown className="h-3.5 w-3.5" />}
                        </button>
                      ) : (
                        flexRender(header.column.columnDef.header, header.getContext())
                      )}
                    </TableHead>
                  );
                })}
              </TableRow>
            ))}
          </TableHeader>

          <TableBody>
            {isLoading ? (
              Array.from({ length: 3 }).map((_, rowIndex) => (
                <TableRow key={`skeleton-${rowIndex}`}>
                  {columns.map((_column, cellIndex) => (
                    <TableCell key={`skeleton-${rowIndex}-${cellIndex}`}>
                      <Skeleton className="h-4 w-full" />
                    </TableCell>
                  ))}
                </TableRow>
              ))
            ) : table.getRowModel().rows.length === 0 ? (
              <TableRow>
                <TableCell colSpan={columns.length} className="h-24 text-center text-muted-foreground">
                  {emptyMessage}
                </TableCell>
              </TableRow>
            ) : (
              table.getRowModel().rows.map((row) => (
                <TableRow key={row.id}>
                  {row.getVisibleCells().map((cell) => (
                    <TableCell key={cell.id}>
                      {flexRender(cell.column.columnDef.cell, cell.getContext())}
                    </TableCell>
                  ))}
                </TableRow>
              ))
            )}
          </TableBody>
        </Table>
      </div>

      <div className="flex items-center justify-between text-sm text-muted-foreground">
        <span>{total === 0 ? "No records" : `Showing ${from}–${to} of ${total}`}</span>
        <div className="flex items-center gap-2">
          <Button variant="outline" size="sm" disabled={page <= 1} onClick={() => onPageChange(page - 1)}>
            Previous
          </Button>
          <span className="tabular-nums">Page {page} of {lastPage}</span>
          <Button variant="outline" size="sm" disabled={page >= lastPage} onClick={() => onPageChange(page + 1)}>
            Next
          </Button>
        </div>
      </div>
    </div>
  );
}
```

- [ ] **Step 4: Verify**

```powershell
npx tsc --noEmit
npm run build
```

Expected: both clean — which also confirms the stray character in Step 2 was removed.

- [ ] **Step 5: Commit**

```bash
git add src/cas.systemtemplate.web.client/src/shared
git commit -m "feat(client): add server-side datatable and its state hook"
```

---

### Task 9: Layouts and the menu provider

**Files:** Create `src/app/providers/MenuProvider.tsx`, `src/app/layouts/Sidebar.tsx`, `src/app/layouts/Header.tsx`, `src/app/layouts/DashboardLayout.tsx`, `src/app/layouts/AuthLayout.tsx`

**Interfaces:**
- Consumes: Task 6's `useAuth`, Task 2's `request`/`API_ROUTES`, Task 5's primitives.
- Produces: `useMenus()` → `{ menus, isLoading }` and `<DashboardLayout />` — the `<Outlet />` shell Task 10's router renders every page inside.

- [ ] **Step 1: Menu provider**

`src/app/providers/MenuProvider.tsx`:

```tsx
import { createContext, useContext, type ReactNode } from "react";
import { useQuery } from "@tanstack/react-query";
import { request } from "@shared/api/httpClient";
import { API_ROUTES } from "@shared/config/api.config";
import { useAuth } from "@app/providers/AuthProvider";

export interface UserSystemMenu {
  menuId: number;
  menuName: string;
  path: string;
  icon?: string | null;
  parentId?: number | null;
  isParent?: boolean | null;
  isSubParent?: boolean | null;
  subMenus: UserSystemMenu[];
}

interface MenuContextValue {
  menus: UserSystemMenu[];
  isLoading: boolean;
}

const MenuContext = createContext<MenuContextValue>({ menus: [], isLoading: false });

export function MenuProvider({ children }: { children: ReactNode }) {
  const { isAuthenticated } = useAuth();

  const { data, isLoading } = useQuery({
    queryKey: ["menus"],
    queryFn: () => request<UserSystemMenu[]>({ url: API_ROUTES.auth.userMenus, method: "GET" }),
    enabled: isAuthenticated,
    staleTime: 5 * 60 * 1000,
  });

  return (
    <MenuContext.Provider value={{ menus: data ?? [], isLoading }}>
      {children}
    </MenuContext.Provider>
  );
}

export function useMenus(): MenuContextValue {
  return useContext(MenuContext);
}
```

- [ ] **Step 2: Sidebar**

`src/app/layouts/Sidebar.tsx`:

```tsx
import { NavLink } from "react-router-dom";
import { Package, Tags, LayoutDashboard, type LucideIcon } from "lucide-react";
import { useMenus } from "@app/providers/MenuProvider";
import { cn } from "@shared/lib/cn";

/** The server stores an icon name; map it to a component, defaulting rather than crashing. */
const ICONS: Record<string, LucideIcon> = { tags: Tags, package: Package };

export function Sidebar() {
  const { menus } = useMenus();

  return (
    <aside className="w-60 shrink-0 border-r bg-muted/30">
      <div className="flex h-14 items-center px-4 font-semibold">CAS System Template</div>
      <nav className="space-y-1 px-2">
        {menus.map((menu) => {
          const Icon = ICONS[menu.icon ?? ""] ?? LayoutDashboard;
          return (
            <NavLink
              key={menu.menuId}
              to={menu.path}
              className={({ isActive }) =>
                cn(
                  "flex items-center gap-2 rounded-md px-3 py-2 text-sm",
                  isActive ? "bg-primary text-primary-foreground" : "hover:bg-muted",
                )
              }
            >
              <Icon className="h-4 w-4" />
              {menu.menuName}
            </NavLink>
          );
        })}
      </nav>
    </aside>
  );
}
```

- [ ] **Step 3: Header**

`src/app/layouts/Header.tsx`:

```tsx
import { useAuth } from "@app/providers/AuthProvider";

export function Header() {
  const { user } = useAuth();

  return (
    <header className="flex h-14 items-center justify-end border-b px-6">
      <div className="text-right">
        <div className="text-sm font-medium">{user?.fullName ?? "—"}</div>
        <div className="text-xs text-muted-foreground">{user?.accessType ?? ""}</div>
      </div>
    </header>
  );
}
```

- [ ] **Step 4: The two layouts**

`src/app/layouts/DashboardLayout.tsx`:

```tsx
import { Outlet } from "react-router-dom";
import { Header } from "@app/layouts/Header";
import { Sidebar } from "@app/layouts/Sidebar";

export function DashboardLayout() {
  return (
    <div className="flex min-h-screen">
      <Sidebar />
      <div className="flex min-w-0 flex-1 flex-col">
        <Header />
        <main className="flex-1 overflow-auto p-6">
          <Outlet />
        </main>
      </div>
    </div>
  );
}
```

`src/app/layouts/AuthLayout.tsx`:

```tsx
import { Outlet } from "react-router-dom";

export function AuthLayout() {
  return (
    <div className="flex min-h-screen items-center justify-center bg-muted/30">
      <div className="w-full max-w-sm rounded-lg border bg-background p-6 shadow-sm">
        <Outlet />
      </div>
    </div>
  );
}
```

- [ ] **Step 5: Verify**

```powershell
npx tsc --noEmit
```

Expected: no output.

- [ ] **Step 6: Commit**

```bash
git add src/cas.systemtemplate.web.client/src/app
git commit -m "feat(client): add menu provider and dashboard layout"
```

---

### Task 10: Providers, guards, and the router

**Files:** Create `src/app/providers/QueryProvider.tsx`, `src/app/providers/AppProviders.tsx`, `src/app/routes/AuthGuard.tsx`, `src/app/routes/PermissionGuard.tsx`, `src/app/routes/routes.config.tsx`, `src/app/routes/router.tsx`; modify `src/App.tsx`

**Interfaces:**
- Consumes: Tasks 6 and 9's providers and layouts.
- Produces: a running app with routing and guards, rendering placeholder pages that Tasks 11 and 12 replace. `ROUTES` is the single place a module's path is registered.

- [ ] **Step 1: Query provider**

`src/app/providers/QueryProvider.tsx`:

```tsx
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { useState, type ReactNode } from "react";
import { ApiError } from "@shared/api/httpClient";

export function QueryProvider({ children }: { children: ReactNode }) {
  const [client] = useState(
    () =>
      new QueryClient({
        defaultOptions: {
          queries: {
            staleTime: 30_000,
            refetchOnWindowFocus: false,
            // 401 and 403 will never succeed on retry; 404 and 409 are answers, not failures.
            retry: (failureCount, error) =>
              !(error instanceof ApiError && error.status >= 400 && error.status < 500) && failureCount < 2,
          },
        },
      }),
  );

  return <QueryClientProvider client={client}>{children}</QueryClientProvider>;
}
```

- [ ] **Step 2: Composed providers**

`src/app/providers/AppProviders.tsx`:

```tsx
import type { ReactNode } from "react";
import { Toaster } from "sonner";
import { AuthProvider } from "@app/providers/AuthProvider";
import { MenuProvider } from "@app/providers/MenuProvider";
import { QueryProvider } from "@app/providers/QueryProvider";

/** One root wrapper, so main.tsx never grows a provider pyramid. */
export function AppProviders({ children }: { children: ReactNode }) {
  return (
    <QueryProvider>
      <AuthProvider>
        <MenuProvider>
          {children}
          <Toaster richColors position="top-right" />
        </MenuProvider>
      </AuthProvider>
    </QueryProvider>
  );
}
```

- [ ] **Step 3: Guards**

`src/app/routes/AuthGuard.tsx`:

```tsx
import { Outlet } from "react-router-dom";
import { useAuth, redirectToIdentityServer } from "@app/providers/AuthProvider";

export function AuthGuard() {
  const { isAuthenticated, isLoading } = useAuth();

  if (isLoading) return <div className="p-8 text-sm text-muted-foreground">Verifying session…</div>;

  if (!isAuthenticated) {
    redirectToIdentityServer();
    return <div className="p-8 text-sm text-muted-foreground">Redirecting to sign in…</div>;
  }

  return <Outlet />;
}
```

`src/app/routes/PermissionGuard.tsx`:

```tsx
import { Outlet } from "react-router-dom";
import { usePermission } from "@shared/hooks/usePermission";

/** Route-level counterpart to <Can>. Renders a plain message rather than
 *  redirecting, so a user who followed a stale link sees why. */
export function PermissionGuard({ permission }: { permission: string }) {
  const { has } = usePermission();

  if (!has(permission)) {
    return (
      <div className="rounded-md border border-dashed p-8 text-center text-sm text-muted-foreground">
        You do not have permission to view this page.
      </div>
    );
  }

  return <Outlet />;
}
```

- [ ] **Step 4: Route configuration**

`src/app/routes/routes.config.tsx`:

```tsx
export const ROUTES = {
  dashboard: "/",
  categories: "/categories",
  items: "/items",
} as const;
```

`src/app/routes/router.tsx`:

```tsx
import { createBrowserRouter, Navigate } from "react-router-dom";
import { DashboardLayout } from "@app/layouts/DashboardLayout";
import { AuthGuard } from "@app/routes/AuthGuard";
import { PermissionGuard } from "@app/routes/PermissionGuard";
import { ROUTES } from "@app/routes/routes.config";

export const router = createBrowserRouter(
  [
    {
      element: <AuthGuard />,
      children: [
        {
          element: <DashboardLayout />,
          children: [
            { path: ROUTES.dashboard, element: <Navigate to={ROUTES.categories} replace /> },
            {
              element: <PermissionGuard permission="category.view" />,
              children: [{ path: ROUTES.categories, element: <div>Categories</div> }],
            },
            {
              element: <PermissionGuard permission="item.view" />,
              children: [{ path: ROUTES.items, element: <div>Items</div> }],
            },
          ],
        },
      ],
    },
    { path: "*", element: <div className="p-8">Page not found.</div> },
  ],
  { basename: "/cas/systemtemplate" },
);
```

- [ ] **Step 5: Wire App.tsx**

```tsx
import { RouterProvider } from "react-router-dom";
import { AppProviders } from "@app/providers/AppProviders";
import { router } from "@app/routes/router";

export default function App() {
  return (
    <AppProviders>
      <RouterProvider router={router} />
    </AppProviders>
  );
}
```

- [ ] **Step 6: Verify — the app actually runs**

```powershell
npx tsc --noEmit
npm run dev
```

Open `http://localhost:5173/cas/systemtemplate/`. Expected, with MSW enabled:
1. The page redirects to `/categories` and renders the dashboard shell — sidebar with **Categories** and **Items**, header showing **Template Developer** and **Administrator**.
2. No console errors; the Network tab shows `verify_token` and `user_menus` served by the mock worker.
3. In the console, run `localStorage.removeItem("accessToken"); location.reload()` — the app must show "Redirecting to sign in…" rather than rendering the shell. Restore the mock token by reloading with mocks on.

- [ ] **Step 7: Commit**

```bash
git add src/cas.systemtemplate.web.client/src
git commit -m "feat(client): compose providers, guards, and router"
```

---

### Task 11: Categories feature — the reference slice

**Files:** Create `src/features/categories/api.ts`, `queries.ts`, `schema.ts`, `components/CategoryFormDialog.tsx`, `components/columns.tsx`, `pages/CategoriesPage.tsx`; modify `src/app/routes/router.tsx`

**Interfaces:**
- Consumes: Task 3's factories, Task 7's dialogs and fields, Task 4's `CategoryDto` types.
- Produces: the canonical feature shape — `api.ts` (one line), `queries.ts` (one line), `schema.ts`, a form dialog, a columns file, and a page. **Every future module is copied from this.**

- [ ] **Step 1: API and queries — two lines of real code**

`src/features/categories/api.ts`:

```ts
import { createCrudApi } from "@shared/api/crudFactory";
import type { CategoryDto, CreateCategoryRequest, UpdateCategoryRequest } from "@features/categories/types";

export const categoriesApi = createCrudApi<CategoryDto, CreateCategoryRequest, UpdateCategoryRequest>("categories");
```

`src/features/categories/queries.ts`:

```ts
import { createCrudQueries } from "@shared/api/queryFactory";
import { categoriesApi } from "@features/categories/api";
import type { CategoryDto, CreateCategoryRequest, UpdateCategoryRequest } from "@features/categories/types";

export const categoryQueries = createCrudQueries<CategoryDto, CreateCategoryRequest, UpdateCategoryRequest>(
  "categories",
  categoriesApi,
);
```

- [ ] **Step 2: Validation schema**

`src/features/categories/schema.ts`:

```ts
import * as yup from "yup";

/** Mirrors CreateCategoryRequestValidator / UpdateCategoryRequestValidator on the server.
 *  The server validates too — this is for immediate feedback, not trust. */
export const categorySchema = yup.object({
  name: yup.string().trim().required("Name is required.").max(150, "Name must be 150 characters or fewer."),
  description: yup.string().trim().max(500, "Description must be 500 characters or fewer.").nullable(),
  isActive: yup.boolean().required(),
});

export type CategoryFormValues = yup.InferType<typeof categorySchema>;

export const categoryDefaults: CategoryFormValues = {
  name: "",
  description: "",
  isActive: true,
};
```

- [ ] **Step 3: The form dialog**

`src/features/categories/components/CategoryFormDialog.tsx`:

```tsx
import { useEffect } from "react";
import { useForm } from "react-hook-form";
import { yupResolver } from "@hookform/resolvers/yup";
import { toast } from "sonner";
import { FormDialog } from "@shared/components/common/FormDialog";
import { TextAreaField, TextField } from "@shared/components/common/fields";
import { ApiError } from "@shared/api/httpClient";
import { categoryQueries } from "@features/categories/queries";
import { categoryDefaults, categorySchema, type CategoryFormValues } from "@features/categories/schema";
import type { CategoryDto } from "@features/categories/types";

interface CategoryFormDialogProps {
  open: boolean;
  category: CategoryDto | undefined;
  onClose: () => void;
}

export function CategoryFormDialog({ open, category, onClose }: CategoryFormDialogProps) {
  const form = useForm<CategoryFormValues>({
    resolver: yupResolver(categorySchema),
    defaultValues: categoryDefaults,
  });

  const create = categoryQueries.useCreate();
  const update = categoryQueries.useUpdate();

  useEffect(() => {
    form.reset(
      category
        ? { name: category.name, description: category.description ?? "", isActive: category.isActive }
        : categoryDefaults,
    );
  }, [category, open, form]);

  async function onSubmit(values: CategoryFormValues) {
    try {
      if (category) {
        await update.mutateAsync({ id: category.id, payload: values });
        toast.success("Category updated.");
      } else {
        await create.mutateAsync({ name: values.name, description: values.description });
        toast.success("Category created.");
      }
      onClose();
    } catch (error) {
      // Map the server's field-keyed 400 back onto the form; anything else is a toast.
      if (error instanceof ApiError && error.isValidation) {
        Object.entries(error.errors ?? {}).forEach(([field, messages]) => {
          form.setError(field.charAt(0).toLowerCase() + field.slice(1) as keyof CategoryFormValues, {
            message: messages[0],
          });
        });
        return;
      }
      toast.error(error instanceof ApiError ? error.message : "Something went wrong.");
    }
  }

  return (
    <FormDialog
      open={open}
      title={category ? "Edit category" : "New category"}
      form={form}
      onSubmit={onSubmit}
      onClose={onClose}
    >
      <TextField name="name" label="Name" placeholder="Stationery" />
      <TextAreaField name="description" label="Description" />
    </FormDialog>
  );
}
```

- [ ] **Step 4: Columns**

`src/features/categories/components/columns.tsx`:

```tsx
import type { ColumnDef } from "@tanstack/react-table";
import { Pencil, Trash2 } from "lucide-react";
import { Badge } from "@shared/components/ui/badge";
import { Button } from "@shared/components/ui/button";
import { Can } from "@shared/components/common/Can";
import type { CategoryDto } from "@features/categories/types";

export function categoryColumns(
  onEdit: (category: CategoryDto) => void,
  onDelete: (category: CategoryDto) => void,
): ColumnDef<CategoryDto, unknown>[] {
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
          <Can permission="category.edit">
            <Button variant="ghost" size="icon" onClick={() => onEdit(row.original)} aria-label="Edit">
              <Pencil className="h-4 w-4" />
            </Button>
          </Can>
          <Can permission="category.delete">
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

- [ ] **Step 5: The page — this is the ≤100-line target**

`src/features/categories/pages/CategoriesPage.tsx`:

```tsx
import { useState } from "react";
import { toast } from "sonner";
import { Button } from "@shared/components/ui/button";
import { Can } from "@shared/components/common/Can";
import { ConfirmDialog } from "@shared/components/common/ConfirmDialog";
import { DataTable } from "@shared/components/common/DataTable";
import { PageHeader } from "@shared/components/common/PageHeader";
import { useDisclosure } from "@shared/hooks/useDisclosure";
import { CategoryFormDialog } from "@features/categories/components/CategoryFormDialog";
import { categoryColumns } from "@features/categories/components/columns";
import { categoryQueries } from "@features/categories/queries";
import type { CategoryDto } from "@features/categories/types";

export default function CategoriesPage() {
  const { data, isLoading } = categoryQueries.useList();
  const remove = categoryQueries.useRemove();
  const formDialog = useDisclosure<CategoryDto>();
  const [pendingDelete, setPendingDelete] = useState<CategoryDto | undefined>();
  const [search, setSearch] = useState("");

  const rows = (data ?? []).filter((category) =>
    category.name.toLowerCase().includes(search.toLowerCase()),
  );

  async function confirmDelete() {
    if (!pendingDelete) return;
    try {
      await remove.mutateAsync(pendingDelete.id);
      toast.success("Category deactivated.");
    } catch {
      toast.error("Could not deactivate the category.");
    } finally {
      setPendingDelete(undefined);
    }
  }

  return (
    <>
      <PageHeader
        title="Categories"
        description="Lookup values that items are grouped by."
        action={
          <Can permission="category.create">
            <Button onClick={() => formDialog.open()}>New category</Button>
          </Can>
        }
      />

      <DataTable
        columns={categoryColumns(formDialog.open, setPendingDelete)}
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

      <CategoryFormDialog
        open={formDialog.isOpen}
        category={formDialog.data}
        onClose={formDialog.close}
      />

      <ConfirmDialog
        open={pendingDelete !== undefined}
        title="Deactivate category?"
        description={`"${pendingDelete?.name}" will be hidden from pickers. Existing items keep their category.`}
        confirmLabel="Deactivate"
        isPending={remove.isPending}
        onConfirm={confirmDelete}
        onCancel={() => setPendingDelete(undefined)}
      />
    </>
  );
}
```

**Note:** `GET /api/categories` returns the full list (the server has no categories table endpoint), so this page filters and renders client-side and passes inert paging props. Items, in Task 12, is the server-side example. Both patterns exist deliberately — `docs/CONVENTIONS.md` records when each applies.

- [ ] **Step 6: Register the route**

In `src/app/routes/router.tsx`, replace `element: <div>Categories</div>` with `element: <CategoriesPage />` and add the import:

```tsx
import CategoriesPage from "@features/categories/pages/CategoriesPage";
```

- [ ] **Step 7: Verify**

```powershell
npx tsc --noEmit
npm run dev
```

At `http://localhost:5173/cas/systemtemplate/categories`, confirm all six:
1. Three rows render — Stationery, Hardware, Archived Supplies — the last showing an **Inactive** badge.
2. **New category** opens the dialog; submitting with an empty name shows *Name is required.* under the field and sends no request.
3. Creating "Test Category" closes the dialog, toasts *Category created.*, and the row appears **without a manual refresh** — proving the factory's invalidation is wired.
4. Creating "Stationery" again shows an error toast reading *A category named 'Stationery' already exists.* — the 409 path.
5. The pencil icon opens the dialog pre-filled; saving toasts *Category updated.*
6. The trash icon opens the confirm dialog; confirming toasts *Category deactivated.* and the row's badge flips to **Inactive**.

Then confirm the size target:

```powershell
(Get-Content src/features/categories/pages/CategoriesPage.tsx | Measure-Object -Line).Lines
```

Expected: **≤ 100**. If it exceeds 100, move logic into the feature's components rather than raising the target.

- [ ] **Step 8: Commit**

```bash
git add src/cas.systemtemplate.web.client/src
git commit -m "feat(categories): add reference feature module"
```

---

### Task 12: Items feature — server-side table, FK select, enum

**Files:** Create `src/features/items/api.ts`, `queries.ts`, `schema.ts`, `components/ItemFormDialog.tsx`, `components/columns.tsx`, `pages/ItemsPage.tsx`; modify `src/app/routes/router.tsx`

**Interfaces:**
- Consumes: Task 3's factories, Task 8's `DataTable`/`useDataTable`, Task 11's `categoryQueries.useDropDown`.
- Produces: the second reference module — the one showing a foreign-key select, an integer enum, and true server-side paging.

- [ ] **Step 1: API and queries**

`src/features/items/api.ts`:

```ts
import { createCrudApi } from "@shared/api/crudFactory";
import type { CreateItemRequest, ItemDto, UpdateItemRequest } from "@features/items/types";

export const itemsApi = createCrudApi<ItemDto, CreateItemRequest, UpdateItemRequest>("items");
```

`src/features/items/queries.ts`:

```ts
import { createCrudQueries } from "@shared/api/queryFactory";
import { itemsApi } from "@features/items/api";
import type { CreateItemRequest, ItemDto, UpdateItemRequest } from "@features/items/types";

export const itemQueries = createCrudQueries<ItemDto, CreateItemRequest, UpdateItemRequest>("items", itemsApi);
```

- [ ] **Step 2: Schema**

`src/features/items/schema.ts`:

```ts
import * as yup from "yup";
import { ItemStatus } from "@features/items/types";

/** Mirrors CreateItemRequestValidator / UpdateItemRequestValidator on the server. */
export const itemSchema = yup.object({
  name: yup.string().trim().required("Name is required.").max(200, "Name must be 200 characters or fewer."),
  description: yup.string().trim().max(1000, "Description must be 1000 characters or fewer.").nullable(),
  categoryId: yup.number().typeError("Select a category.").min(1, "Select a category.").required(),
  unitPrice: yup.number().typeError("Unit price must be a number.").min(0, "Unit price cannot be negative.").required(),
  quantity: yup.number().typeError("Quantity must be a number.").min(0, "Quantity cannot be negative.").required(),
  status: yup
    .number()
    .oneOf([ItemStatus.Draft, ItemStatus.Active, ItemStatus.Discontinued], "Select a status.")
    .required(),
  isActive: yup.boolean().required(),
});

export type ItemFormValues = yup.InferType<typeof itemSchema>;

export const itemDefaults: ItemFormValues = {
  name: "",
  description: "",
  categoryId: 0,
  unitPrice: 0,
  quantity: 0,
  status: ItemStatus.Draft,
  isActive: true,
};
```

- [ ] **Step 3: Form dialog with the FK select and enum select**

`src/features/items/components/ItemFormDialog.tsx`:

```tsx
import { useEffect } from "react";
import { useForm } from "react-hook-form";
import { yupResolver } from "@hookform/resolvers/yup";
import { toast } from "sonner";
import { FormDialog } from "@shared/components/common/FormDialog";
import { NumberField, SelectField, TextAreaField, TextField } from "@shared/components/common/fields";
import { ApiError } from "@shared/api/httpClient";
import { categoryQueries } from "@features/categories/queries";
import { itemQueries } from "@features/items/queries";
import { itemDefaults, itemSchema, type ItemFormValues } from "@features/items/schema";
import { ITEM_STATUS_LABELS, type ItemDto } from "@features/items/types";

interface ItemFormDialogProps {
  open: boolean;
  item: ItemDto | undefined;
  onClose: () => void;
}

export function ItemFormDialog({ open, item, onClose }: ItemFormDialogProps) {
  const form = useForm<ItemFormValues>({ resolver: yupResolver(itemSchema), defaultValues: itemDefaults });
  const { data: categories } = categoryQueries.useDropDown();
  const create = itemQueries.useCreate();
  const update = itemQueries.useUpdate();

  useEffect(() => {
    form.reset(
      item
        ? {
            name: item.name,
            description: item.description ?? "",
            categoryId: item.categoryId,
            unitPrice: item.unitPrice,
            quantity: item.quantity,
            status: item.status,
            isActive: item.isActive,
          }
        : itemDefaults,
    );
  }, [item, open, form]);

  async function onSubmit(values: ItemFormValues) {
    try {
      if (item) {
        await update.mutateAsync({ id: item.id, payload: values });
        toast.success("Item updated.");
      } else {
        const { isActive: _ignored, ...payload } = values;
        await create.mutateAsync(payload);
        toast.success("Item created.");
      }
      onClose();
    } catch (error) {
      if (error instanceof ApiError && error.isValidation) {
        Object.entries(error.errors ?? {}).forEach(([field, messages]) => {
          form.setError((field.charAt(0).toLowerCase() + field.slice(1)) as keyof ItemFormValues, {
            message: messages[0],
          });
        });
        return;
      }
      toast.error(error instanceof ApiError ? error.message : "Something went wrong.");
    }
  }

  return (
    <FormDialog
      open={open}
      title={item ? "Edit item" : "New item"}
      form={form}
      onSubmit={onSubmit}
      onClose={onClose}
    >
      <TextField name="name" label="Name" />
      <TextAreaField name="description" label="Description" />
      <SelectField
        name="categoryId"
        label="Category"
        numeric
        options={(categories ?? []).map((option) => ({ value: option.id, label: option.name }))}
      />
      <div className="grid grid-cols-2 gap-3">
        <NumberField name="unitPrice" label="Unit price" step="0.01" />
        <NumberField name="quantity" label="Quantity" />
      </div>
      <SelectField
        name="status"
        label="Status"
        numeric
        options={Object.entries(ITEM_STATUS_LABELS).map(([value, label]) => ({ value: Number(value), label }))}
      />
    </FormDialog>
  );
}
```

- [ ] **Step 4: Columns**

`src/features/items/components/columns.tsx`:

```tsx
import type { ColumnDef } from "@tanstack/react-table";
import { Pencil, Trash2 } from "lucide-react";
import { Badge } from "@shared/components/ui/badge";
import { Button } from "@shared/components/ui/button";
import { Can } from "@shared/components/common/Can";
import { ITEM_STATUS_LABELS, type ItemDto } from "@features/items/types";

/** Maps a column id to the server's SortableColumns entry.
 *  A column absent from this map renders unsortable — which is correct,
 *  because the server rejects anything not in its own list. */
export const ITEM_SORT_KEYS: Record<string, string> = {
  name: "Name",
  unitPrice: "UnitPrice",
  quantity: "Quantity",
  status: "Status",
};

export function itemColumns(
  onEdit: (item: ItemDto) => void,
  onDelete: (item: ItemDto) => void,
): ColumnDef<ItemDto, unknown>[] {
  return [
    { accessorKey: "name", header: "Name" },
    { accessorKey: "categoryName", header: "Category" },
    {
      accessorKey: "unitPrice",
      header: "Unit price",
      cell: ({ row }) => row.original.unitPrice.toFixed(2),
    },
    { accessorKey: "quantity", header: "Quantity" },
    {
      accessorKey: "status",
      header: "Status",
      cell: ({ row }) => <Badge variant="outline">{ITEM_STATUS_LABELS[row.original.status]}</Badge>,
    },
    {
      id: "actions",
      header: "",
      cell: ({ row }) => (
        <div className="flex justify-end gap-1">
          <Can permission="item.edit">
            <Button variant="ghost" size="icon" onClick={() => onEdit(row.original)} aria-label="Edit">
              <Pencil className="h-4 w-4" />
            </Button>
          </Can>
          <Can permission="item.delete">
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

- [ ] **Step 5: The page**

`src/features/items/pages/ItemsPage.tsx`:

```tsx
import { useState } from "react";
import { toast } from "sonner";
import { Button } from "@shared/components/ui/button";
import { Can } from "@shared/components/common/Can";
import { ConfirmDialog } from "@shared/components/common/ConfirmDialog";
import { DataTable } from "@shared/components/common/DataTable";
import { PageHeader } from "@shared/components/common/PageHeader";
import { useDataTable } from "@shared/hooks/useDataTable";
import { useDisclosure } from "@shared/hooks/useDisclosure";
import { ItemFormDialog } from "@features/items/components/ItemFormDialog";
import { ITEM_SORT_KEYS, itemColumns } from "@features/items/components/columns";
import { itemQueries } from "@features/items/queries";
import type { ItemDto } from "@features/items/types";

export default function ItemsPage() {
  const table = useDataTable({ defaultSort: "Name" });
  const { data, isLoading } = itemQueries.useTable(table.request);
  const remove = itemQueries.useRemove();
  const formDialog = useDisclosure<ItemDto>();
  const [pendingDelete, setPendingDelete] = useState<ItemDto | undefined>();

  async function confirmDelete() {
    if (!pendingDelete) return;
    try {
      await remove.mutateAsync(pendingDelete.id);
      toast.success("Item deactivated.");
    } catch {
      toast.error("Could not deactivate the item.");
    } finally {
      setPendingDelete(undefined);
    }
  }

  return (
    <>
      <PageHeader
        title="Items"
        description="Stock records, paged and sorted by the server."
        action={
          <Can permission="item.create">
            <Button onClick={() => formDialog.open()}>New item</Button>
          </Can>
        }
      />

      <DataTable
        columns={itemColumns(formDialog.open, setPendingDelete)}
        data={data?.data ?? []}
        isLoading={isLoading}
        total={data?.recordsFiltered ?? 0}
        page={table.page}
        pageSize={table.pageSize}
        sortColumn={table.sortColumn}
        sortDirection={table.sortDirection}
        search={table.search}
        sortKeyFor={(columnId) => ITEM_SORT_KEYS[columnId]}
        onSearchChange={table.setSearch}
        onSort={table.onSort}
        onPageChange={table.onPageChange}
      />

      <ItemFormDialog open={formDialog.isOpen} item={formDialog.data} onClose={formDialog.close} />

      <ConfirmDialog
        open={pendingDelete !== undefined}
        title="Deactivate item?"
        description={`"${pendingDelete?.name}" will no longer appear in active listings.`}
        confirmLabel="Deactivate"
        isPending={remove.isPending}
        onConfirm={confirmDelete}
        onCancel={() => setPendingDelete(undefined)}
      />
    </>
  );
}
```

- [ ] **Step 6: Register the route**

In `router.tsx`, replace `element: <div>Items</div>` with `element: <ItemsPage />` and import `ItemsPage from "@features/items/pages/ItemsPage"`.

- [ ] **Step 7: Verify**

```powershell
npx tsc --noEmit
npm run dev
```

At `/cas/systemtemplate/items`, confirm all seven:
1. Ten rows render and the footer reads **Showing 1–10 of 25**.
2. **Next** advances to rows 11–20 and the footer follows; **Previous** returns.
3. Clicking **Unit price** sorts ascending, clicking again descending — and the first row's price changes accordingly, proving the sort key reached the server rather than being applied locally.
4. Typing `Stationery` in the search box narrows the count — proving the `Category.Name` searchable column works through the join.
5. **New item** shows a Category select populated from the dropdown endpoint and a Status select showing Draft/Active/Discontinued.
6. Submitting with no category selected shows *Select a category.* and sends no request.
7. Creating a valid item toasts *Item created.* and the table refreshes without a manual reload.

Then check the page size:

```powershell
(Get-Content src/features/items/pages/ItemsPage.tsx | Measure-Object -Line).Lines
```

Expected: **≤ 100**.

- [ ] **Step 8: Commit**

```bash
git add src/cas.systemtemplate.web.client/src
git commit -m "feat(items): add reference feature with server-side datatable"
```

---

### Task 13: Type generation script, client docs, and full verification

**Files:** Create `src/cas.systemtemplate.web.client/README.md`; modify `package.json`, `.env.example`, `docs/CONVENTIONS.md`, `docs/RUNTIME-ACCEPTANCE.md`

**Interfaces:**
- Consumes: everything above.
- Produces: `npm run gen:api-types`, the client's own README, and the client conventions a later generator is written against.

- [ ] **Step 1: Wire the type generator**

Add to `package.json` scripts:

```json
"gen:api-types": "openapi-typescript https://localhost:7013/swagger/v1/swagger.json -o src/shared/types/api.generated.ts"
```

Add to the client README (Step 3) that this requires the .NET API running with a reachable database, and that until it is run, `src/features/*/types.ts` and `src/shared/types/api.types.ts` are **hand-written to match the server's DTOs exactly** — the file header of each says so.

Add this header comment to the top of `src/shared/types/api.types.ts` and both feature `types.ts` files:

```ts
// Hand-written to match the server DTOs exactly. Once the API is reachable,
// `npm run gen:api-types` produces api.generated.ts from its OpenAPI document;
// treat any disagreement between the two as a bug in this file.
```

- [ ] **Step 2: Add the remaining scripts**

```json
"lint": "eslint . --max-warnings 0",
"typecheck": "tsc --noEmit"
```

- [ ] **Step 3: The client README**

`src/cas.systemtemplate.web.client/README.md` covering: prerequisites (Node 20+), `npm install`, `.env` setup with both modes (`VITE_ENABLE_MOCKS=true` for no backend; unset with the .NET server running on 7013 for the real API), `npm run dev`, `npm run build`, `npm run typecheck`, `npm run lint`, `npm run gen:api-types`, the folder layout, and a short "adding a module" walkthrough naming the six files a feature needs and pointing at `features/categories/` as the copy source.

- [ ] **Step 4: Extend `docs/CONVENTIONS.md`**

Add a **Client conventions** section, each rule with its reason:

1. **Features reach the API only through `createCrudApi` + `createCrudQueries`.** A hand-written axios call in a feature bypasses the cache-invalidation wiring, so a create would leave a stale list on screen.
2. **No component reads `res.data.data`.** `request<T>` unwraps `ApiResponse<T>`; a component that unwraps again is coupled to the envelope and breaks when it changes.
3. **A list page is composition, not logic** — `PageHeader` + `DataTable` + a form dialog + a confirm dialog, target ≤ 100 lines. Logic that grows past that belongs in the feature's `components/` or a hook.
4. **Permission strings are duplicated deliberately**, in `[HasPermission]` on the server and `<Can>`/`PermissionGuard` on the client. They must be identical: if they drift the element renders and the call 403s, which is far harder to notice than an element that simply does not appear.
5. **Server-side tables pass `sortKeyFor`** mapping column ids to the server's `SortableColumns` entries. A column absent from that map is unsortable by design, because the server rejects unknown sort columns and falls back silently.
6. **Client validation mirrors the server's validators and is never trusted.** The server validates every request regardless; yup exists for immediate feedback, and 400 responses are mapped back onto the form.
7. **Mocks are development-only** and gated behind `VITE_ENABLE_MOCKS`, so a production build cannot ship a fake API.

- [ ] **Step 5: Extend `docs/RUNTIME-ACCEPTANCE.md`**

Add a `## Client` section listing the checks that need the real backend rather than MSW: run the .NET API, start the client with `VITE_ENABLE_MOCKS` unset, and confirm sign-in redirects to the identity server, `verify_token` populates the header, the sidebar is built from the server's menus, Categories CRUD round-trips, and the Items table's paging, sorting and search all match the server's counts. Note that the mocked run verifies composition and wiring but **not** the contract — only this section does.

- [ ] **Step 6: Full verification**

```powershell
cd C:\Source\New\CAS.SystemTemplate.Web\src\cas.systemtemplate.web.client
npm run typecheck
npm run lint
npm run build
```

All three must be clean. Then confirm, with real output:

```powershell
# No `any` in committed source
Select-String -Path src/**/*.ts,src/**/*.tsx -Pattern ":\s*any\b" | Where-Object { $_.Path -notlike "*ui*" }
# No component unwrapping the envelope itself
Select-String -Path src/features/**/*.ts,src/features/**/*.tsx -Pattern "data\.data"
# Both reference pages meet the size target
(Get-Content src/features/categories/pages/CategoriesPage.tsx | Measure-Object -Line).Lines
(Get-Content src/features/items/pages/ItemsPage.tsx | Measure-Object -Line).Lines
```

Expected: the first two return nothing; both line counts are ≤ 100.

Finally, with `npm run dev` running, click through both pages once more and confirm the browser console is free of errors and React warnings.

- [ ] **Step 7: Commit**

```bash
git add src/cas.systemtemplate.web.client docs
git commit -m "docs(client): add readme, client conventions, and type generation script"
```

---

## Self-Review

**Spec coverage.** Spec §8's client structure maps to Tasks 1, 9, 10; its seven DRY mechanisms map as follows — `createCrudApi` → Task 3; `createCrudQueries` → Task 3; `<DataTable>` bound to the server contract → Task 8; `<FormDialog>` + RHF fields → Task 7; `usePermission`/`<Can>` → Task 6; the single response-unwrapping interceptor → Task 2; `gen:api-types` → Task 13. The dependency baseline is the Global Constraints list. The ≤100-LOC target is asserted in Tasks 11, 12, and 13. The auth flow (§8 "Auth flow") is Tasks 6, 9, 10.

**Gap found and closed.** Spec §8 lists a `ThemeProvider` and a `SettingsProvider` in the app shell. Neither has a task: nothing in the two reference modules reads a theme or a setting, and shipping an unused provider in a template guarantees every future project inherits scaffolding it never wires up. They are dropped rather than stubbed — a stub is worse, since it looks wired. Recorded here rather than silently omitted; add them when a module needs them.

**Second gap, deliberate.** Spec §8 shows `shared/components/common/` including a breadcrumb, and `app/layouts/` including a mobile drawer. Neither is built. The two reference pages do not need them, and YAGNI applies harder in a template than anywhere else.

**Placeholder scan.** No TBD, no "add error handling", no "similar to Task N". Every code step carries the code; every verification step names the command and the expected result. Task 8 Step 2 contains a deliberate non-compiling character, flagged in the step itself, so a transcription that is never built gets caught.

**Type consistency.** `ApiResponse<T>`, `DataTableRequest`, `DataTableResponse<T>`, `DropDownDto`, `ApiError`, `request<T>`, `requestVoid`, `CrudApi<TDto,TCreate,TUpdate>`, `createCrudApi`, `createCrudQueries`, `useDisclosure<T>`, `useDataTable`, `usePermission`, `Can`, `FormDialog`, `ConfirmDialog`, `PageHeader`, `DataTable`, `CategoryDto`, `ItemDto`, `ItemStatus`, `ITEM_STATUS_LABELS` are spelled identically where defined and where consumed. `ItemStatus` is a const object plus a union type rather than a TS `enum`, matching the integer the server serializes. Feature `types.ts` files are created in Task 4 (so the mocks compile) and consumed from Task 11 onward — noted in both places.
