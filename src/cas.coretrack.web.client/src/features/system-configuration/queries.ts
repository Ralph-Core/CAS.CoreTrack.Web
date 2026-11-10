import { useQuery, type UseQueryResult } from "@tanstack/react-query";
import { createCrudQueries } from "@shared/api/queryFactory";
import type { ApiError } from "@shared/api/httpClient";
import type { DropDownDto } from "@shared/types/api.types";
import {
  systemMenusApi,
  userAccessApi,
  userAccessTypesApi,
} from "@features/system-configuration/api";
import type {
  CreateSystemMenuRequest,
  CreateUserAccessRequest,
  CreateUserAccessTypeRequest,
  SystemMenuDto,
  UpdateSystemMenuRequest,
  UpdateUserAccessRequest,
  UpdateUserAccessTypeRequest,
  UserAccessDto,
  UserAccessTypeDto,
} from "@features/system-configuration/types";

export const systemMenuQueries = createCrudQueries<
  SystemMenuDto,
  CreateSystemMenuRequest,
  UpdateSystemMenuRequest
>("system-menus", systemMenusApi);

export const userAccessTypeQueries = createCrudQueries<
  UserAccessTypeDto,
  CreateUserAccessTypeRequest,
  UpdateUserAccessTypeRequest
>("user-access-types", userAccessTypesApi);

export const userAccessQueries = createCrudQueries<
  UserAccessDto,
  CreateUserAccessRequest,
  UpdateUserAccessRequest
>("user-access", userAccessApi);

/** Users with no active grant yet. Not part of the CRUD factory surface. */
export function useAvailableUsers(): UseQueryResult<DropDownDto[], ApiError> {
  return useQuery({
    queryKey: ["user-access", "available-users"],
    queryFn: () => userAccessApi.getAvailableUsers(),
  });
}
