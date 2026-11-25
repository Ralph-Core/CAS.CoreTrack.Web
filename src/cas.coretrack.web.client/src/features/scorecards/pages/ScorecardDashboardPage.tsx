import { IconPlus } from "@tabler/icons-react";
import { Link } from "react-router-dom";
import { ROUTES } from "@app/routes/routes.config";
import { Button } from "@shared/components/ui/button";
import { Can } from "@shared/components/common/Can";
import { DataTable } from "@shared/components/common/DataTable";
import { PageHeader } from "@shared/components/common/PageHeader";
import { ExportCsvButton } from "@shared/coretrack/components/ExportCsvButton";
import { SummaryTiles } from "@shared/coretrack/components/SummaryTiles";
import { useIsReadOnlyView } from "@shared/coretrack/lib/readOnlyView";
import { LoadError } from "@features/scorecards/components/LoadError";
import { ScorecardFilters } from "@features/scorecards/components/ScorecardFilters";
import { SCORECARD_CSV_COLUMNS, SCORECARD_SORT_KEYS, scorecardColumns } from "@features/scorecards/components/columns";
import { useScorecardDashboard } from "@features/scorecards/hooks/useScorecardDashboard";
import { useScorecardRowActions } from "@features/scorecards/hooks/useScorecardRowActions";
import { SCORECARD_PERMISSIONS } from "@features/scorecards/lib/scorecardRules";

/** Scorecard dashboard: tiles, Export CSV and New record, then the server-paged table. */
export default function ScorecardDashboardPage() {
  const dashboard = useScorecardDashboard();
  const actionsFor = useScorecardRowActions();
  const readOnly = useIsReadOnlyView();
  const { table, records } = dashboard;
  const matching = records.data?.recordsFiltered ?? 0;

  return (
    <div className="min-w-0 space-y-6">
      <PageHeader
        title="Scorecard Summary"
        description="Overview of scorecard metrics"
        action={
          <div className="flex flex-wrap justify-end gap-2">
            <ExportCsvButton
              columns={SCORECARD_CSV_COLUMNS}
              getRows={dashboard.exportRows}
              fileName="scorecard-export"
              disabled={matching === 0}
              confirm={{
                description: `You are about to export all ${matching} record${matching === 1 ? "" : "s"} matching the active filters and search. All pages will be included, not just the current page.`,
              }}
            />
            {/* HR view-only and Admin previews never create, even when the permission is held. */}
            {readOnly ? null : (
              <Can permission={SCORECARD_PERMISSIONS.create}>
                <Button asChild>
                  <Link to={ROUTES.scorecardNew}><IconPlus aria-hidden />New record</Link>
                </Button>
              </Can>
            )}
          </div>
        }
      />

      <SummaryTiles label="Scorecard summary" tiles={dashboard.tiles} isLoading={dashboard.tilesLoading} placeholderCount={4} />

      {records.isError ? <LoadError error={records.error} what="the scorecards" onRetry={() => void records.refetch()} /> : null}

      <DataTable
        columns={scorecardColumns(actionsFor)}
        data={records.data?.data ?? []}
        isLoading={records.isLoading}
        total={matching}
        page={table.page}
        pageSize={table.pageSize}
        sortColumn={table.sortColumn}
        sortDirection={table.sortDirection}
        search={table.search}
        sortKeyFor={(columnId) => SCORECARD_SORT_KEYS[columnId]}
        onSearchChange={(value) => { table.setSearch(value); table.onPageChange(1); }}
        onSort={table.onSort}
        onPageChange={table.onPageChange}
        searchLabel="Search scorecards"
        emptyMessage="No scorecards found."
        toolbar={
          <ScorecardFilters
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
