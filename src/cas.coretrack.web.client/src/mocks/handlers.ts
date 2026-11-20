import { HttpResponse, http } from "msw";
import type { ApiResponse, DataTableRequest, DataTableResponse } from "@shared/types/api.types";
import type { CategoryDto } from "@features/categories/types";
import type { ItemDto } from "@features/items/types";
import { isPreviewCode, PREVIEW_HEADER, type PreviewCode } from "@shared/coretrack/lib/preview";
import {
  MOCK_ROLE,
  mockCategories,
  mockItems,
  mockMenusFor,
  mockPreviewUser,
  mockUser,
} from "./fixtures";
import { savedSignatureHandlers } from "./savedSignatures";

function ok<T>(data: T, message = ""): ApiResponse<T> {
  return { isSuccess: true, message, data };
}

function fail(message: string, errors?: Record<string, string[]>) {
  return { isSuccess: false, message, ...(errors ? { errors } : {}) };
}

/** The preview the server would honour: a valid header from a caller who may preview. */
function honouredPreview(request: Request): PreviewCode | null {
  const header = request.headers.get(PREVIEW_HEADER);
  return mockUser.canPreview && isPreviewCode(header) ? header : null;
}

const SAFE_METHODS = new Set(["GET", "HEAD", "OPTIONS"]);

// Mutable copies so create/update/delete are visible in the running app.
let categories = [...mockCategories];
let items = [...mockItems];
let nextCategoryId = categories.length + 1;
let nextItemId = items.length + 1;

export const handlers = [
  // Permission denial. The server's [HasPermission] attribute throws ForbiddenException,
  // which ExceptionHandlingMiddleware turns into a 403 carrying the same ApiResponse
  // envelope as every other failure — so the client's ApiError path is identical to any
  // other error, and this is the shape it sees.
  //
  // Registered only for the reduced-permission fixture role (VITE_MOCK_ROLE=readonly).
  // MSW matches in declaration order, so while that role is active this answers every
  // POST /api/categories; in the default role it is not in the list at all and cannot
  // shadow the real create handler. Reaching it takes a call the UI does not offer —
  // <Can permission="category.create"> already hides the button — so use the devtools
  // console or a temporarily removed <Can> gate to exercise it.
  ...(MOCK_ROLE === "readonly"
    ? [
        http.post("/api/categories", () =>
          HttpResponse.json(fail("Missing permission 'category.create'."), { status: 403 })),
      ]
    : []),

  // Admin previews are read-only (PreviewReadOnlyMiddleware): every write answers 409 with
  // the standard envelope, except the POST …/table list reads the server marks
  // [ReadDuringPreview]. Returning nothing falls through to the handlers below.
  http.all("/api/*", ({ request }) => {
    if (!honouredPreview(request) || SAFE_METHODS.has(request.method)) return;
    if (request.method === "POST" && new URL(request.url).pathname.endsWith("/table")) return;
    return HttpResponse.json({ isSuccess: false, message: "Preview is read-only", errors: null }, { status: 409 });
  }),

  http.get("/api/health", () =>
    HttpResponse.json(ok({ status: "ok", serverTime: new Date().toISOString() }))),

  http.get("/api/authentication/verify_token", ({ request }) => {
    const preview = honouredPreview(request);
    return HttpResponse.json(ok(preview ? { ...mockUser, ...mockPreviewUser[preview] } : mockUser));
  }),
  http.get("/api/authentication/user_menus", ({ request }) => {
    const preview = honouredPreview(request);
    return HttpResponse.json(
      ok({
        accessTypes: preview ? [preview] : mockUser.accessTypes,
        menus: mockMenusFor(preview ?? "ADMIN"),
        preview,
        canPreview: mockUser.canPreview,
      }),
    );
  }),
  http.get("/api/authentication/user_menu_paths", ({ request }) => {
    const flatten = (menus: ReturnType<typeof mockMenusFor>): string[] =>
      menus.flatMap((menu) => [menu.path, ...flatten(menu.subMenus)]);
    return HttpResponse.json(ok(flatten(mockMenusFor(honouredPreview(request) ?? "ADMIN"))));
  }),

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
      ...(body.description ? { description: body.description } : {}),
      isActive: true,
      createdAt: new Date().toISOString(),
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

    // The server's SortableColumns are PascalCase C# property names (they feed a
    // dynamic-LINQ parser); ItemDto's keys are camelCase, so the incoming column
    // name must be mapped before indexing.
    const SORT_KEYS: Record<string, keyof ItemDto> = {
      Name: "name",
      UnitPrice: "unitPrice",
      Quantity: "quantity",
      Status: "status",
      CreatedAt: "createdAt",
    };
    const column = SORT_KEYS[body.sortColumn ?? "Name"] ?? "name";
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

  ...savedSignatureHandlers,
];
