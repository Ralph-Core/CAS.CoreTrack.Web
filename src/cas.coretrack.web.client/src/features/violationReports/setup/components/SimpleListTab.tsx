import { Button } from "@shared/components/ui/button";
import { Can } from "@shared/components/common/Can";
import { useDisclosure } from "@shared/hooks/useDisclosure";
import { listColumns, setupActions } from "@features/violationReports/setup/components/setupColumns";
import { SetupFormDialog } from "@features/violationReports/setup/components/SetupFormDialog";
import { SetupTable } from "@features/violationReports/setup/components/SetupTable";
import { attempt, useSetupMutations } from "@features/violationReports/setup/hooks/useSetupMutations";
import { LIST_KINDS, filterList, listBody } from "@features/violationReports/setup/lib/setupRules";
import { listQueries } from "@features/violationReports/setup/queries";
import type { SetupListDto, SetupListKind } from "@features/violationReports/setup/types";

/** Violation types, offense levels or sanctions: one table, one dialog, retire / reactivate instead of delete. */
export function SimpleListTab({ kind }: { kind: SetupListKind }) {
  const spec = LIST_KINDS[kind];
  const queries = listQueries[kind];
  const list = queries.useList();
  const changes = useSetupMutations(queries);
  const dialog = useDisclosure<SetupListDto>();

  const actionsFor = (row: SetupListDto) =>
    setupActions(spec.singular, row, {
      edit: () => dialog.open(row),
      reactivate: () => attempt(() => changes.update(row.id, listBody(kind, row, true)), `Reactivated ${spec.singular}.`),
      retire: () => attempt(() => changes.retire(row.id), `Retired ${spec.singular}.`),
    });

  return (
    <div className="space-y-3">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <p className="max-w-prose text-sm text-muted-foreground">{spec.hint}</p>
        <Can permission="ovrsettings.create"><Button onClick={() => dialog.open()}>Add {spec.singular}</Button></Can>
      </div>
      <SetupTable
        columns={listColumns(kind, actionsFor)}
        rows={list.data}
        isLoading={list.isLoading}
        error={list.error}
        onRetry={() => void list.refetch()}
        what={`the ${spec.title.toLowerCase()}`}
        search={filterList}
        emptyMessage={`No ${spec.title.toLowerCase()} yet.`}
      />
      <SetupFormDialog kind={kind} open={dialog.isOpen} row={dialog.data} onClose={dialog.close} />
    </div>
  );
}
