import { useQuery, type UseQueryResult } from "@tanstack/react-query";
import { createCrudQueries } from "@shared/api/queryFactory";
import type { ApiError } from "@shared/api/httpClient";
import { dashboardApi } from "@features/dashboard/api";
import type { HomeDto } from "@features/dashboard/types";

export const dashboardQueries = createCrudQueries<HomeDto, never, never>("dashboard", dashboardApi);

/** The Home read model. `enabled` is false without `global.view`, so no request is made. */
export function useHome(enabled: boolean): UseQueryResult<HomeDto, ApiError> {
  return useQuery({
    queryKey: [...dashboardQueries.keys.all, "home"],
    queryFn: () => dashboardApi.getHome(),
    enabled,
    // Always refetch on mount: module sign mutations invalidate only their own keys, so the global
    // 30 s staleTime would show an old awaiting count right after signing and coming back Home.
    refetchOnMount: "always",
  });
}
