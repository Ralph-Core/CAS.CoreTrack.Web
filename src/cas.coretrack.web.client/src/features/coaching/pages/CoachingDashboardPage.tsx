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
import { COACHING_CSV_COLUMNS, COACHING_SORT_KEYS, coachingColumns } from "@features/coaching/components/columns";
import { TemplateDownloadDialog } from "@features/coaching/components/TemplateDownloadDialog";
import { useCoachingDashboard } from "@features/coaching/hooks/useCoachingDashboard";
import { useTemplateDownload } from "@features/coaching/hooks/useCoachingDocuments";
import { useCoachingRowActions } from "@features/coaching/hooks/useCoachingRowActions";
import { COACHING_PERMISSIONS } from "@features/coaching/lib/coachingRules";

/** Coaching dashboard (old "Coaching Summary"): tiles, Export CSV and New record, then the server-paged table. */
export default function CoachingDashboardPage() {
  const dashboard = useCoachingDashboard();
  const download = useTemplateDownload();
  const actionsFor = useCoachingRowActions({ onDownload: download.open });
  const readOnly = useIsReadOnlyView();
  const { table, records } = dashboard;
  const matching = records.data?.recordsFiltered ?? 0;

  return (
    <div className="min-w-0 space-y-6">
      <PageHeader
        title="Coaching Summary"
        description="Overview of coaching metrics"
        action={
          <div className="flex flex-wrap justify-end gap-2">
            <ExportCsvButton
              columns={COACHING_CSV_COLUMNS}
              getRows={dashboard.exportRows}
              fileName="coaching-export"
              disabled={matching === 0}
              confirm={{
                description: `You are about to export all ${matching} record${matching === 1 ? "" : "s"} matching the active filters and search. All pages will be included, not just the current page.`,
              }}
            />
            {/* Admin previews never create, even when the permission is held. */}
            {readOnly ? null : (
              <Can permission={COACHING_PERMISSIONS.create}>
                <Button asChild>
                  <Link to={ROUTES.coachingNew}><IconPlus aria-hidden />New record</Link>
                </Button>
              </Can>
            )}
          </div>
        }
      />

      <SummaryTiles label="Coaching summary" tiles={dashboard.tiles} isLoading={dashboard.tilesLoading} placeholderCount={3} />

      {records.isError ? <LoadError error={records.error} what="the coaching logs" onRetry={() => void records.refetch()} /> : null}

      <DataTable
        columns={coachingColumns(actionsFor)}
        data={records.data?.data ?? []}
        isLoading={records.isLoading}
        total={matching}
        page={table.page}
        pageSize={table.pageSize}
        sortColumn={table.sortColumn}
        sortDirection={table.sortDirection}
        search={table.search}
        sortKeyFor={(columnId) => COACHING_SORT_KEYS[columnId]}
        onSearchChange={(value) => { table.setSearch(value); table.onPageChange(1); }}
        onSort={table.onSort}
        onPageChange={table.onPageChange}
        searchLabel="Search coaching logs"
        emptyMessage="No coaching records found."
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

      <TemplateDownloadDialog download={download} />
    </div>
  );
}
