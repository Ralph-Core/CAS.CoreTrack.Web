import { useMemo, useState } from "react";
import { IconCheck, IconClock, IconFile } from "@tabler/icons-react";
import { useDataTable } from "@shared/hooks/useDataTable";
import type { SummaryTile } from "@shared/coretrack/components/SummaryTiles";
import {
  useInvalidateOvrs, useOvrBusinessUnits, useOvrDashboardSummary, useOvrDepartments, useOvrTable,
} from "@features/violationReports/queries";
import type { OvrTableRequest } from "@features/violationReports/types";

/** State and data behind the OVR dashboard: paging, the two filters and the tiles (as PIP's). */
export function useOvrDashboard() {
  const invalidate = useInvalidateOvrs();
  const table = useDataTable({ defaultSort: "ReportDate", defaultDirection: "desc" });
  const [departmentId, setDepartmentId] = useState<number | null>(null);
  const [businessUnitId, setBusinessUnitId] = useState<number | null>(null);
  const departments = useOvrDepartments();
  const businessUnits = useOvrBusinessUnits(departmentId);

  const filters = useMemo(
    () => ({ departmentId: departmentId ?? undefined, businessUnitId: businessUnitId ?? undefined }),
    [departmentId, businessUnitId],
  );
  const body = useMemo<OvrTableRequest>(() => ({ ...table.request, ...filters }), [table.request, filters]);

  const records = useOvrTable(body);
  // The tiles follow the department / business unit filters but not the table's search box.
  const summary = useOvrDashboardSummary(filters);
  const counts = summary.data;

  // BR-OVR-004: Completed = the Employee and the Supervisor have both signed.
  const tiles: SummaryTile[] = [
    { key: "records", label: "Records", value: counts?.records ?? null, hint: "All time", icon: IconFile },
    { key: "completed", label: "Completed", value: counts?.completed ?? null, hint: "Signed by employee and supervisor", icon: IconCheck },
    { key: "pending", label: "Pending", value: counts?.pending ?? null, hint: "Waiting on a signature", icon: IconClock },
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

  /** Clears the filters and the search, then reloads everything. */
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
