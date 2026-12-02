import { useQueryClient } from "@tanstack/react-query";
import { createCrudQueries } from "@shared/api/queryFactory";
import {
  levelMapApi, offenseItemsApi, offenseLevelsApi, sanctionMapApi, sanctionTypesApi, violationTypesApi,
} from "@features/violationReports/setup/api";
import type {
  LevelMapBody, LevelMapDto, OffenseItemBody, OffenseItemDto, SanctionMapBody, SanctionMapDto, SetupListBody, SetupListDto,
  SetupListKind,
} from "@features/violationReports/setup/types";

export const violationTypeQueries = createCrudQueries<SetupListDto, SetupListBody, SetupListBody>("ovr-settings/violation-types", violationTypesApi);
export const offenseLevelQueries = createCrudQueries<SetupListDto, SetupListBody, SetupListBody>("ovr-settings/offense-levels", offenseLevelsApi);
export const sanctionTypeQueries = createCrudQueries<SetupListDto, SetupListBody, SetupListBody>("ovr-settings/sanction-types", sanctionTypesApi);
export const offenseItemQueries = createCrudQueries<OffenseItemDto, OffenseItemBody, OffenseItemBody>("ovr-settings/offense-items", offenseItemsApi);
export const levelMapQueries = createCrudQueries<LevelMapDto, LevelMapBody, never>("ovr-settings/level-map", levelMapApi);
export const sanctionMapQueries = createCrudQueries<SanctionMapDto, SanctionMapBody, never>("ovr-settings/sanction-map", sanctionMapApi);

/** The three simple lists by kind. */
export const listQueries: Record<SetupListKind, typeof violationTypeQueries> = {
  "violation-types": violationTypeQueries,
  "offense-levels": offenseLevelQueries,
  "sanction-types": sanctionTypeQueries,
};

/**
 * Every setup list shows names from the others, and the report form's cascade (`violation-reports` keys) reads the same
 * data, so any change refetches all of it.
 */
export function useInvalidateSetup(): () => Promise<void> {
  const client = useQueryClient();
  return () => client.invalidateQueries({
    predicate: (q) => q.queryKey[0] === "violation-reports" || String(q.queryKey[0]).startsWith("ovr-settings/"),
  });
}
