import { createCrudApi } from "@shared/api/crudFactory";
import { request } from "@shared/api/httpClient";
import type { HomeDto } from "@features/dashboard/types";

export const dashboardApi = {
  ...createCrudApi<HomeDto, never, never>("dashboard"),
  getHome: () => request<HomeDto>({ url: "/api/dashboard/home", method: "GET" }),
};
