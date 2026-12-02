import { createCrudApi } from "@shared/api/crudFactory";
import type {
  LevelMapBody, LevelMapDto, OffenseItemBody, OffenseItemDto, SanctionMapBody, SanctionMapDto, SetupListBody, SetupListDto,
} from "@features/violationReports/setup/types";

/**
 * `OvrSettingsController` (`api/ovr-settings/...`, `ovrsettings.*`, real Admin only). The factory covers the list
 * (`getAll`), `create`, `update` and `remove` (retire) of each list. The maps use `getAll`, `create` and `remove` (a real
 * delete by `mapId`); a map has nothing to edit. `getById` is an endpoint for the lists only; `getDropDown` and
 * `getTable` are not endpoints here (the lists are plain arrays: dozens of rows).
 */
export const violationTypesApi = createCrudApi<SetupListDto, SetupListBody, SetupListBody>("ovr-settings/violation-types");
export const offenseLevelsApi = createCrudApi<SetupListDto, SetupListBody, SetupListBody>("ovr-settings/offense-levels");
export const sanctionTypesApi = createCrudApi<SetupListDto, SetupListBody, SetupListBody>("ovr-settings/sanction-types");
export const offenseItemsApi = createCrudApi<OffenseItemDto, OffenseItemBody, OffenseItemBody>("ovr-settings/offense-items");
export const levelMapApi = createCrudApi<LevelMapDto, LevelMapBody, never>("ovr-settings/level-map");
export const sanctionMapApi = createCrudApi<SanctionMapDto, SanctionMapBody, never>("ovr-settings/sanction-map");
