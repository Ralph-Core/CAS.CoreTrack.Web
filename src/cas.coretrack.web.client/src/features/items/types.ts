// Hand-written to match the server DTOs exactly. Once the API is reachable,
// `npm run gen:api-types` produces api.generated.ts from its OpenAPI document;
// treat any disagreement between the two as a bug in this file.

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
