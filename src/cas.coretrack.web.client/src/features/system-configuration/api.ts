import { createCrudApi } from "@shared/api/crudFactory";
import { request } from "@shared/api/httpClient";
import type { DropDownDto } from "@shared/types/api.types";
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

export const systemMenusApi = createCrudApi<
  SystemMenuDto,
  CreateSystemMenuRequest,
  UpdateSystemMenuRequest
>("system-menus");

export const userAccessTypesApi = createCrudApi<
  UserAccessTypeDto,
  CreateUserAccessTypeRequest,
  UpdateUserAccessTypeRequest
>("user-access-types");

export const userAccessApi = {
  ...createCrudApi<UserAccessDto, CreateUserAccessRequest, UpdateUserAccessRequest>("user-access"),
  getAvailableUsers: () =>
    request<DropDownDto[]>({ url: "/api/user-access/available-users", method: "GET" }),
};
