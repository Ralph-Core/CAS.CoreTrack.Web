import { useMemo, useState } from "react";
import { useQueryClient } from "@tanstack/react-query";
import { IconCircleCheck, IconClipboardList, IconClock } from "@tabler/icons-react";
import { useDataTable } from "@shared/hooks/useDataTable";
import type { SummaryTile } from "@shared/coretrack/components/SummaryTiles";
import { scorecardsApi } from "@features/scorecards/api";
import { scorecardQueries, useScorecardTable } from "@features/scorecards/queries";
import type { ScorecardListItemDto, ScorecardTableRequest } from "@features/scorecards/types";

/** The server's page cap (QueryableExtensions.ApplyPaging); export walks every page of the filter. */
const EXPORT_PAGE = 500;

/**
 * A count-only request: one row, the dashboard's filters, and the status as the search. The
 * server's search covers Status (ScorecardService.TableOptions), so recordsFiltered is the count
 * of that status within the caller's scope and filters.
 */
function statusCountRequest(status: string, filters: Partial<ScorecardTableRequest>): ScorecardTableRequest {
  return { draw: 1, start: 0, length: 1, sortDirection: "desc", search: status, ...filters };
}

/** State and data behind the Scorecard dashboard: paging, the two filters, the tiles and the export. */
export function useScorecardDashboard() {
  const client = useQueryClient();
  const table = useDataTable({ defaultSort: "EvaluationDate", defaultDirection: "desc" });
  const [departmentId, setDepartmentId] = useState<number | null>(null);
  const [businessUnitId, setBusinessUnitId] = useState<number | null>(null);

  const filters = useMemo(
    () => ({ departmentId: departmentId ?? undefined, businessUnitId: businessUnitId ?? undefined }),
    [departmentId, businessUnitId],
  );
  const body = useMemo<ScorecardTableRequest>(() => ({ ...table.request, ...filters }), [table.request, filters]);

  const records = useScorecardTable(body);
  const pending = useScorecardTable(statusCountRequest("Pending", filters));
  const completed = useScorecardTable(statusCountRequest("Completed", filters));

  const tiles: SummaryTile[] = [
    { key: "total", label: "Total scorecards", value: records.data?.recordsTotal ?? null, icon: IconClipboardList },
    { key: "pending", label: "Pending acknowledgement", value: pending.data?.recordsFiltered ?? null, icon: IconClock, tone: "warning" },
    { key: "completed", label: "Completed", value: completed.data?.recordsFiltered ?? null, icon: IconCircleCheck, tone: "success" },
  ];

  function changeDepartment(id: number | null) {
    setDepartmentId(id);
    setBusinessUnitId(null); // a team of the old department would empty the table
    table.onPageChange(1);
  }

  function changeBusinessUnit(id: number | null) {
    setBusinessUnitId(id);
    table.onPageChange(1);
  }

  /** Old handleRefresh: clear the filters and the search, then reload everything. */
  function refresh() {
    setDepartmentId(null);
    setBusinessUnitId(null);
    table.setSearch("");
    table.onPageChange(1);
    void client.invalidateQueries({ queryKey: scorecardQueries.keys.all });
  }

  /** Every row matching the current filters, search and sort, all pages (old onExportAll). */
  async function exportRows(): Promise<ScorecardListItemDto[]> {
    const rows: ScorecardListItemDto[] = [];
    for (let start = 0; ; start += EXPORT_PAGE) {
      const page = await scorecardsApi.getScorecardTable({ ...body, start, length: EXPORT_PAGE });
      rows.push(...page.data);
      if (page.data.length < EXPORT_PAGE || rows.length >= page.recordsFiltered) return rows;
    }
  }

  return {
    table, records, tiles, departmentId, businessUnitId,
    tilesLoading: records.isLoading || pending.isLoading || completed.isLoading,
    isRefreshing: records.isFetching && !records.isLoading,
    changeDepartment, changeBusinessUnit, refresh, exportRows,
  };
}
