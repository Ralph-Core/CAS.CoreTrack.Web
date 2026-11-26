import { useMemo, useState } from "react";
import { IconCheck, IconClock, IconFile } from "@tabler/icons-react";
import { useDataTable } from "@shared/hooks/useDataTable";
import type { SummaryTile } from "@shared/coretrack/components/SummaryTiles";
import { coachingApi } from "@features/coaching/api";
import {
  useCoachingBusinessUnits, useCoachingDashboardSummary, useCoachingDepartments, useCoachingTable, useInvalidateCoaching,
} from "@features/coaching/queries";
import type { CoachingListItemDto, CoachingTableRequest } from "@features/coaching/types";

/** The server's page cap (QueryableExtensions.ApplyPaging); export walks every page of the filter. */
const EXPORT_PAGE = 500;

/** State and data behind the coaching dashboard: paging, the two filters, the tiles and the export. */
export function useCoachingDashboard() {
  const invalidate = useInvalidateCoaching();
  const table = useDataTable({ defaultSort: "CoachingDate", defaultDirection: "desc" });
  const [departmentId, setDepartmentId] = useState<number | null>(null);
  const [businessUnitId, setBusinessUnitId] = useState<number | null>(null);
  const departments = useCoachingDepartments();
  const businessUnits = useCoachingBusinessUnits(departmentId);

  const filters = useMemo(
    () => ({ departmentId: departmentId ?? undefined, businessUnitId: businessUnitId ?? undefined }),
    [departmentId, businessUnitId],
  );
  const body = useMemo<CoachingTableRequest>(() => ({ ...table.request, ...filters }), [table.request, filters]);

  const records = useCoachingTable(body);
  // The tiles follow the department / business unit filters but not the table's search box.
  const summary = useCoachingDashboardSummary(filters);
  const counts = summary.data;

  // Scorecard's and Performance Evaluation's tiles and wording (prototype dashboards), all-time counts.
  const tiles: SummaryTile[] = [
    { key: "records", label: "Records", value: counts?.records ?? null, hint: "All time", icon: IconFile },
    { key: "completed", label: "Completed", value: counts?.completed ?? null, hint: "Acknowledged by the employee", icon: IconCheck },
    { key: "pending", label: "Pending", value: counts?.pending ?? null, hint: "Waiting on the employee", icon: IconClock },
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
    void invalidate();
  }

  /** Every row matching the current filters, search and sort, all pages (old onExportAll). */
  async function exportRows(): Promise<CoachingListItemDto[]> {
    const rows: CoachingListItemDto[] = [];
    for (let start = 0; ; start += EXPORT_PAGE) {
      const page = await coachingApi.getCoachingTable({ ...body, start, length: EXPORT_PAGE });
      rows.push(...page.data);
      if (page.data.length < EXPORT_PAGE || rows.length >= page.recordsFiltered) return rows;
    }
  }

  return {
    table, records, tiles, departmentId, businessUnitId,
    departmentOptions: departments.data, businessUnitOptions: businessUnits.data,
    tilesLoading: summary.isLoading,
    isRefreshing: records.isFetching && !records.isLoading,
    changeDepartment, changeBusinessUnit, refresh, exportRows,
  };
}
