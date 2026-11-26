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
import { DepartmentFilterBar } from "@features/scorecards/components/ScorecardFilters";
import { EVALUATION_CSV_COLUMNS, EVALUATION_SORT_KEYS, evaluationColumns } from "@features/performanceEvaluations/components/columns";
import { useEvaluationDashboard } from "@features/performanceEvaluations/hooks/useEvaluationDashboard";
import { useEvaluationRowActions } from "@features/performanceEvaluations/hooks/useEvaluationRowActions";
import { EVALUATION_PERMISSIONS } from "@features/performanceEvaluations/lib/evaluationRules";

/** Performance Evaluation dashboard (HR mode's home): tiles, Export CSV and New record, then the server-paged table. */
export default function EvaluationDashboardPage() {
  const dashboard = useEvaluationDashboard();
  const actionsFor = useEvaluationRowActions();
  const readOnly = useIsReadOnlyView();
  const { table, records } = dashboard;
  const matching = records.data?.recordsFiltered ?? 0;

  return (
    <div className="min-w-0 space-y-6">
      <PageHeader
        title="Performance Evaluation Summary"
        description="Overview of performance evaluation records"
        action={
          <div className="flex flex-wrap justify-end gap-2">
            <ExportCsvButton
              columns={EVALUATION_CSV_COLUMNS}
              getRows={dashboard.exportRows}
              fileName="performance-evaluation-export"
              disabled={matching === 0}
              confirm={{
                description: `You are about to export all ${matching} record${matching === 1 ? "" : "s"} matching the active filters and search. All pages will be included, not just the current page.`,
              }}
            />
            {/* HR view-only and Admin previews never create, even when the permission is held. */}
            {readOnly ? null : (
              <Can permission={EVALUATION_PERMISSIONS.create}>
                <Button asChild>
                  <Link to={ROUTES.performanceEvaluationNew}><IconPlus aria-hidden />New record</Link>
                </Button>
              </Can>
            )}
          </div>
        }
      />

      <SummaryTiles label="Performance evaluation summary" tiles={dashboard.tiles} isLoading={dashboard.tilesLoading} placeholderCount={4} />

      {records.isError ? <LoadError error={records.error} what="the evaluations" onRetry={() => void records.refetch()} /> : null}

      <DataTable
        columns={evaluationColumns(actionsFor)}
        data={records.data?.data ?? []}
        isLoading={records.isLoading}
        total={matching}
        page={table.page}
        pageSize={table.pageSize}
        sortColumn={table.sortColumn}
        sortDirection={table.sortDirection}
        search={table.search}
        sortKeyFor={(columnId) => EVALUATION_SORT_KEYS[columnId]}
        onSearchChange={(value) => { table.setSearch(value); table.onPageChange(1); }}
        onSort={table.onSort}
        onPageChange={table.onPageChange}
        searchLabel="Search evaluations"
        emptyMessage="No performance evaluations found."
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
