import { useMemo, useState } from "react";
import { IconBuildingSkyscraper, IconCheck, IconClock, IconFile } from "@tabler/icons-react";
import { useDataTable } from "@shared/hooks/useDataTable";
import type { SummaryTile } from "@shared/coretrack/components/SummaryTiles";
import { performanceEvaluationsApi } from "@features/performanceEvaluations/api";
import {
  useEvaluationBusinessUnits, useEvaluationDashboardSummary, useEvaluationDepartments, useEvaluationTable,
  useInvalidateEvaluations,
} from "@features/performanceEvaluations/queries";
import type { EvaluationListItemDto, EvaluationTableRequest } from "@features/performanceEvaluations/types";

/** The server's page cap (QueryableExtensions.ApplyPaging); export walks every page of the filter. */
const EXPORT_PAGE = 500;

/** State and data behind the evaluation dashboard: paging, the two filters, the tiles and the export. */
export function useEvaluationDashboard() {
  const invalidate = useInvalidateEvaluations();
  const table = useDataTable({ defaultSort: "EvaluationDate", defaultDirection: "desc" });
  const [departmentId, setDepartmentId] = useState<number | null>(null);
  const [businessUnitId, setBusinessUnitId] = useState<number | null>(null);
  // The PEV-scoped lists (HR sees the SFR3 departments only).
  const departments = useEvaluationDepartments();
  const businessUnits = useEvaluationBusinessUnits(departmentId);

  const filters = useMemo(
    () => ({ departmentId: departmentId ?? undefined, businessUnitId: businessUnitId ?? undefined }),
    [departmentId, businessUnitId],
  );
  const body = useMemo<EvaluationTableRequest>(() => ({ ...table.request, ...filters }), [table.request, filters]);

  const records = useEvaluationTable(body);
  // The tiles follow the department / business unit filters but not the table's search box.
  const summary = useEvaluationDashboardSummary(filters);
  const counts = summary.data;

  // Scorecard's tiles and wording (prototype dashboards), all-time counts.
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
    void invalidate();
  }

  /** Every row matching the current filters, search and sort, all pages (old onExportAll). */
  async function exportRows(): Promise<EvaluationListItemDto[]> {
    const rows: EvaluationListItemDto[] = [];
    for (let start = 0; ; start += EXPORT_PAGE) {
      const page = await performanceEvaluationsApi.getEvaluationTable({ ...body, start, length: EXPORT_PAGE });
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
