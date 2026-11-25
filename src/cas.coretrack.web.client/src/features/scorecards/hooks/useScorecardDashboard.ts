import { useMemo, useState } from "react";
import { useQueryClient } from "@tanstack/react-query";
import { IconBuildingSkyscraper, IconCheck, IconClock, IconFile } from "@tabler/icons-react";
import { useDataTable } from "@shared/hooks/useDataTable";
import type { SummaryTile } from "@shared/coretrack/components/SummaryTiles";
import { scorecardsApi } from "@features/scorecards/api";
import { scorecardQueries, useScorecardDashboardSummary, useScorecardTable } from "@features/scorecards/queries";
import type { ScorecardListItemDto, ScorecardTableRequest } from "@features/scorecards/types";

/** The server's page cap (QueryableExtensions.ApplyPaging); export walks every page of the filter. */
const EXPORT_PAGE = 500;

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
  // The tiles follow the department / business unit filters but not the table's search box.
  const summary = useScorecardDashboardSummary(filters);
  const counts = summary.data;

  // Prototype order and wording; all-time counts (Ralph, 2026-11-25), so the first hint says so.
  const tiles: SummaryTile[] = [
    { key: "records", label: "Records", value: counts?.records ?? null, hint: "All time", icon: IconFile },
    { key: "completed", label: "Completed", value: counts?.completed ?? null, hint: "Acknowledged by the employee", icon: IconCheck },
    { key: "pending", label: "Pending", value: counts?.pending ?? null, hint: "Waiting on the employee", icon: IconClock },
    {
      key: "sfr3-employees", label: "SFR3 Employees", value: counts?.sfr3Employees ?? null,
      hint: "Include SFR3 metrics in the summary", icon: IconBuildingSkyscraper,
    },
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
    tilesLoading: summary.isLoading,
    isRefreshing: records.isFetching && !records.isLoading,
    changeDepartment, changeBusinessUnit, refresh, exportRows,
  };
}
