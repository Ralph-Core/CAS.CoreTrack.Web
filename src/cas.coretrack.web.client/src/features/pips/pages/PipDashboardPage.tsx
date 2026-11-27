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
import { CheckInDialog } from "@features/pips/components/CheckInDialog";
import { PIP_SORT_KEYS, pipColumns } from "@features/pips/components/columns";
import { useCheckInDialog } from "@features/pips/hooks/useCheckInDialog";
import { usePipDashboard } from "@features/pips/hooks/usePipDashboard";
import { usePipRowActions } from "@features/pips/hooks/usePipRowActions";
import { PIP_PERMISSIONS } from "@features/pips/lib/pipRules";

/** PIP dashboard (old "PIP Summary"): tiles and New record, then the server-paged table with its row menu. */
export default function PipDashboardPage() {
  const dashboard = usePipDashboard();
  const dialog = useCheckInDialog();
  const actionsFor = usePipRowActions({ onAddCheckIn: dialog.openCreate });
  const readOnly = useIsReadOnlyView();
  const { table, records } = dashboard;

  return (
    <div className="min-w-0 space-y-6">
      <PageHeader
        title="PIP Summary"
        description="Overview of Performance Improvement Plans"
        action={
          // Admin previews never create, even when the permission is held.
          readOnly ? null : (
            <Can permission={PIP_PERMISSIONS.create}>
              <Button asChild>
                <Link to={ROUTES.pipNew}><IconPlus aria-hidden />New record</Link>
              </Button>
            </Can>
          )
        }
      />

      <SummaryTiles label="PIP summary" tiles={dashboard.tiles} isLoading={dashboard.tilesLoading} placeholderCount={3} />

      {records.isError ? <LoadError error={records.error} what="the PIPs" onRetry={() => void records.refetch()} /> : null}

      <DataTable
        columns={pipColumns(actionsFor)}
        data={records.data?.data ?? []}
        isLoading={records.isLoading}
        total={records.data?.recordsFiltered ?? 0}
        page={table.page}
        pageSize={table.pageSize}
        sortColumn={table.sortColumn}
        sortDirection={table.sortDirection}
        search={table.search}
        sortKeyFor={(columnId) => PIP_SORT_KEYS[columnId]}
        onSearchChange={(value) => { table.setSearch(value); table.onPageChange(1); }}
        onSort={table.onSort}
        onPageChange={table.onPageChange}
        searchLabel="Search PIPs"
        emptyMessage="No PIP records found."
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

      <CheckInDialog dialog={dialog} />
    </div>
  );
}
