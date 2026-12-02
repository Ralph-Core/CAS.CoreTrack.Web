import { IconPlus } from "@tabler/icons-react";
import { Link } from "react-router-dom";
import { ROUTES } from "@app/routes/routes.config";
import { Button } from "@shared/components/ui/button";
import { Can } from "@shared/components/common/Can";
import { DataTable } from "@shared/components/common/DataTable";
import { PageHeader } from "@shared/components/common/PageHeader";
import { SummaryTiles } from "@shared/coretrack/components/SummaryTiles";
import { useIsReadOnlyView } from "@shared/coretrack/lib/readOnlyView";
import { LoadError } from "@features/scorecards/components/LoadError";
import { DepartmentFilterBar } from "@features/scorecards/components/ScorecardFilters";
import { OVR_SORT_KEYS, ovrColumns } from "@features/violationReports/components/columns";
import { useOvrDashboard } from "@features/violationReports/hooks/useOvrDashboard";
import { useOvrRowActions } from "@features/violationReports/hooks/useOvrRowActions";
import { OVR_PERMISSIONS } from "@features/violationReports/lib/ovrRules";

/** OVR dashboard: tiles and New record, then the server-paged table with its row menu. */
export default function OvrDashboardPage() {
  const dashboard = useOvrDashboard();
  const actionsFor = useOvrRowActions();
  const readOnly = useIsReadOnlyView();
  const { table, records } = dashboard;

  return (
    <div className="min-w-0 space-y-6">
      <PageHeader
        title="Violation Reports"
        description="Overview of Ops Violation Reports"
        action={
          // Admin previews never create, even when the permission is held.
          readOnly ? null : (
            <Can permission={OVR_PERMISSIONS.create}>
              <Button asChild>
                <Link to={ROUTES.violationReportNew}><IconPlus aria-hidden />New record</Link>
              </Button>
            </Can>
          )
        }
      />

      <SummaryTiles label="Violation report summary" tiles={dashboard.tiles} isLoading={dashboard.tilesLoading} placeholderCount={3} />

      {records.isError ? <LoadError error={records.error} what="the violation reports" onRetry={() => void records.refetch()} /> : null}

      <DataTable
        columns={ovrColumns(actionsFor)}
        data={records.data?.data ?? []}
        isLoading={records.isLoading}
        total={records.data?.recordsFiltered ?? 0}
        page={table.page}
        pageSize={table.pageSize}
        sortColumn={table.sortColumn}
        sortDirection={table.sortDirection}
        search={table.search}
        sortKeyFor={(columnId) => OVR_SORT_KEYS[columnId]}
        onSearchChange={(value) => { table.setSearch(value); table.onPageChange(1); }}
        onSort={table.onSort}
        onPageChange={table.onPageChange}
        searchLabel="Search violation reports"
        emptyMessage="No violation reports found."
        toolbar={
          <DepartmentFilterBar
            departments={dashboard.departmentOptions}
            businessUnits={dashboard.businessUnitOptions}
            departmentId={dashboard.departmentId}
            businessUnitId={dashboard.businessUnitId}
            onDepartmentChange={dashboard.changeDepartment}
            onBusinessUnitChange={dashboard.changeBusinessUnit}
            onRefresh={dashboard.refresh}
            isRefreshing={dashboard.isRefreshing}
          />
        }
      />
    </div>
  );
}
