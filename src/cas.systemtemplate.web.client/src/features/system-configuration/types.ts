// Hand-written to match the server DTOs exactly. Once the API is reachable,
// `npm run gen:api-types` produces api.generated.ts from its OpenAPI document;
// treat any disagreement between the two as a bug in this file.

export interface SystemMenuDto {
  id: number;
  userAccessTypeId: number;
  accessType: string;
  menuName: string;
  menuPath: string;
  menuIcon?: string | null;
  parentId?: number | null;
  parentName?: string | null;
  isParent?: boolean | null;
  isSubParent?: boolean | null;
  orderBy?: number | null;
}

export interface CreateSystemMenuRequest {
  userAccessTypeId: number;
  menuName: string;
  menuPath: string;
  menuIcon?: string | null;
  parentId?: number | null;
  isParent?: boolean | null;
  isSubParent?: boolean | null;
  orderBy?: number | null;
}

export type UpdateSystemMenuRequest = CreateSystemMenuRequest;

export interface UserAccessDto {
  id: number;
  userId: number;
  userFullName: string;
  userEmail: string;
  userAccessId: number;
  accessType: string;
  isActive: boolean;
  createdDate: string;
}

export interface CreateUserAccessRequest {
  userId: number;
  userAccessId: number;
}

export interface UpdateUserAccessRequest {
  userAccessId: number;
  isActive: boolean;
}

export interface UserAccessTypeDto {
  id: number;
  accessType: string;
  isActive: boolean;
  menuCount: number;
  activeGrantCount: number;
}

export interface CreateUserAccessTypeRequest {
  accessType: string;
}

export interface UpdateUserAccessTypeRequest {
  accessType: string;
  isActive: boolean;
}
