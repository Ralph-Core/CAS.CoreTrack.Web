import { useMemo, useState } from "react";
import { IconCheck, IconClock, IconFile } from "@tabler/icons-react";
import { useDataTable } from "@shared/hooks/useDataTable";
import type { SummaryTile } from "@shared/coretrack/components/SummaryTiles";
import {
  useInvalidatePips, usePipBusinessUnits, usePipDashboardSummary, usePipDepartments, usePipTable,
} from "@features/pips/queries";
import type { PipTableRequest } from "@features/pips/types";

/** State and data behind the PIP dashboard: paging, the two filters and the tiles. */
export function usePipDashboard() {
  const invalidate = useInvalidatePips();
  const table = useDataTable({ defaultSort: "ReportDate", defaultDirection: "desc" });
  const [departmentId, setDepartmentId] = useState<number | null>(null);
  const [businessUnitId, setBusinessUnitId] = useState<number | null>(null);
  const departments = usePipDepartments();
  const businessUnits = usePipBusinessUnits(departmentId);

  const filters = useMemo(
    () => ({ departmentId: departmentId ?? undefined, businessUnitId: businessUnitId ?? undefined }),
    [departmentId, businessUnitId],
  );
  const body = useMemo<PipTableRequest>(() => ({ ...table.request, ...filters }), [table.request, filters]);

  const records = usePipTable(body);
  // The tiles follow the department / business unit filters but not the table's search box.
  const summary = usePipDashboardSummary(filters);
  const counts = summary.data;

  // The siblings' tiles and wording (prototype dashboards), all-time counts. BR-PIP-004: Completed = the PIP and
  // every live check-in signed by the employee.
  const tiles: SummaryTile[] = [
    { key: "records", label: "Records", value: counts?.records ?? null, hint: "All time", icon: IconFile },
    { key: "completed", label: "Completed", value: counts?.completed ?? null, hint: "PIP and every check-in signed", icon: IconCheck },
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

  return {
    table, records, tiles, departmentId, businessUnitId,
    departmentOptions: departments.data, businessUnitOptions: businessUnits.data,
    tilesLoading: summary.isLoading,
    isRefreshing: records.isFetching && !records.isLoading,
    changeDepartment, changeBusinessUnit, refresh,
  };
}
