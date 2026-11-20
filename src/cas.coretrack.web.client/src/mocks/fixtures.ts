import { decodeToken } from "@shared/lib/jwt";
import type { CategoryDto } from "@features/categories/types";
import type { ItemDto } from "@features/items/types";

/** A JWT-shaped token: base64url header.payload.signature. The signature is not
 *  verified anywhere in the client — only the server checks it — so a fixed
 *  placeholder is honest here rather than misleading. */
function encodeSegment(value: object): string {
  return btoa(JSON.stringify(value)).replace(/\+/g, "-").replace(/\//g, "_").replace(/=+$/, "");
}

/**
 * Two fixture roles, because a single all-permissions token leaves the client's
 * permission-denial code unexecuted: `<Can>`'s fallback branch and
 * `PermissionGuard`'s message branch only render for a user who lacks something.
 *
 * `readonly` deliberately omits `item.view` as well as every write permission, so a
 * mocked run exercises both denial shapes at once — Categories renders with its
 * create/edit/delete controls hidden (`<Can>`), and /items renders PermissionGuard's
 * "You do not have permission to view this page." instead of the page (`PermissionGuard`).
 * Add "item.view" to this array if you want both pages to render read-only instead.
 */
export const MOCK_ROLE_PERMISSIONS = {
  full: [
    "category.view", "category.create", "category.edit", "category.delete",
    "item.view", "item.create", "item.edit", "item.delete",
    "systemsettings.view", "systemsettings.create", "systemsettings.edit", "systemsettings.delete",
  ],
  readonly: ["category.view"],
} as const;

export type MockRole = keyof typeof MOCK_ROLE_PERMISSIONS;

/** Selected by VITE_MOCK_ROLE; anything but "readonly" (including unset) means full. */
export const MOCK_ROLE: MockRole =
  import.meta.env.VITE_MOCK_ROLE === "readonly" ? "readonly" : "full";

/** Comma-separated, exactly as the identity server issues the `permissions` claim. */
export const MOCK_PERMISSIONS = MOCK_ROLE_PERMISSIONS[MOCK_ROLE].join(",");

/** Marks a token as one this file issued. A real token has a real signature here. */
const MOCK_SIGNATURE = "mock-signature-not-verified-by-the-client";

export const MOCK_TOKEN = [
  encodeSegment({ alg: "RS256", typ: "JWT" }),
  encodeSegment({
    user_id: "1",
    email: "developer@onecoredevit.com",
    permissions: MOCK_PERMISSIONS,
    exp: Math.floor(Date.now() / 1000) + 60 * 60 * 8,
  }),
  MOCK_SIGNATURE,
].join(".");

/**
 * True for a token this file issued whose `permissions` claim no longer matches the
 * current VITE_MOCK_ROLE — a leftover from the previous role. Without this, changing
 * VITE_MOCK_ROLE would appear to do nothing, because `main.tsx` seeds a token only when
 * localStorage has none. Anything with a different signature segment is treated as a
 * real token and is never reported stale, so it is never clobbered.
 */
export function isStaleFixtureToken(token: string): boolean {
  if (token.split(".")[2] !== MOCK_SIGNATURE) return false;
  return decodeToken(token)?.permissions !== MOCK_PERMISSIONS;
}

export const mockUser = {
  userId: 1,
  referenceId: 1001,
  firstName: "Template",
  lastName: "Developer",
  email: "developer@onecoredevit.com",
  fullName: "Template Developer",
  departmentId: 1,
  accessTypes: ["ADMIN"],
  userAccessId: 1,
  accessType: "Administrator",
  // The client reads permissions from this payload, not from the token claim, so this
  // is what VITE_MOCK_ROLE actually switches. The claim below is kept in step only so
  // isStaleFixtureToken can still detect a token left over from the other role.
  permissions: MOCK_ROLE_PERMISSIONS[MOCK_ROLE],
};

export const mockMenus = [
  { menuId: 1, menuName: "Categories", path: "/categories", icon: "tags", isParent: false, isSubParent: false, subMenus: [] },
  { menuId: 2, menuName: "Items", path: "/items", icon: "package", isParent: false, isSubParent: false, subMenus: [] },
];

export const mockCategories: CategoryDto[] = [
  { id: 1, name: "Stationery", description: "Pens, paper, folders", isActive: true, createdAt: "2026-09-01T09:00:00" },
  { id: 2, name: "Hardware", description: "Cables and adapters", isActive: true, createdAt: "2026-09-01T09:05:00" },
  { id: 3, name: "Archived Supplies", isActive: false, createdAt: "2026-08-01T09:00:00", updatedAt: "2026-09-01T10:00:00" },
];

export const mockItems: ItemDto[] = Array.from({ length: 25 }, (_, index) => ({
  id: index + 1,
  name: `Item ${index + 1}`,
  ...(index % 3 === 0 ? { description: `Description for item ${index + 1}` } : {}),
  categoryId: (index % 2) + 1,
  categoryName: index % 2 === 0 ? "Stationery" : "Hardware",
  unitPrice: (index + 1) * 10,
  quantity: index + 1,
  status: ((index % 3) + 1) as 1 | 2 | 3,
  isActive: true,
  createdAt: "2026-09-01T09:00:00",
}));
