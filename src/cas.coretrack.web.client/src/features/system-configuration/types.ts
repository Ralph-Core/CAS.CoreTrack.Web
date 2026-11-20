// Hand-written to match the server DTOs exactly. Once the API is reachable,
// `npm run gen:api-types` produces api.generated.ts from its OpenAPI document;
// treat any disagreement between the two as a bug in this file.

export interface SystemMenuDto {
  id: number;
  menuName: string;
  menuPath: string;
  menuIcon: string | null;
  parentMenuId: number | null;
  parentMenuName: string | null;
  isParent: boolean;
  isSubParent: boolean;
  displayOrder: number | null;
  isActive: boolean;
  /** The multi-select value: every active access type this menu is granted to. */
  userAccessTypeIds: number[];
  /** Display only. */
  accessTypeNames: string[];
}

export interface CreateSystemMenuRequest {
  menuName: string;
  menuPath: string;
  menuIcon?: string | null;
  parentMenuId?: number | null;
  isParent: boolean;
  isSubParent: boolean;
  displayOrder?: number | null;
  userAccessTypeIds: number[];
}

export type UpdateSystemMenuRequest = CreateSystemMenuRequest & { isActive: boolean };

export interface UserAccessDto {
  id: number;
  userId: number;
  userFullName: string;
  userEmail: string;
  userAccessTypeId: number;
  accessTypeCode: string;
  accessTypeName: string;
  isActive: boolean;
  createdAt: string;
}

export interface CreateUserAccessRequest {
  userId: number;
  userAccessTypeId: number;
}

export interface UpdateUserAccessRequest {
  userAccessTypeId: number;
  isActive: boolean;
}

export interface UserAccessTypeDto {
  id: number;
  accessTypeCode: string;
  accessTypeName: string;
  displayOrder: number | null;
  isActive: boolean;
  menuCount: number;
  activeGrantCount: number;
}

export interface CreateUserAccessTypeRequest {
  accessTypeCode: string;
  accessTypeName: string;
  displayOrder?: number | null;
}

/** No code: AccessTypeCode is read-only after create. */
export interface UpdateUserAccessTypeRequest {
  accessTypeName: string;
  displayOrder?: number | null;
  isActive: boolean;
}
