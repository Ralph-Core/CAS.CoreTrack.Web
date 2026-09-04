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
