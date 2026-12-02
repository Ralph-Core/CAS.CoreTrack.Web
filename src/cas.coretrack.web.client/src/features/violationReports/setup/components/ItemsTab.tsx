import { useState } from "react";
import { Button } from "@shared/components/ui/button";
import { Can } from "@shared/components/common/Can";
import { useDisclosure } from "@shared/hooks/useDisclosure";
import { itemColumns, setupActions } from "@features/violationReports/setup/components/setupColumns";
import { ItemFormDialog } from "@features/violationReports/setup/components/ItemFormDialog";
import { SetupTable } from "@features/violationReports/setup/components/SetupTable";
import { PickFilter } from "@features/violationReports/setup/components/PickFilter";
import { attempt, useSetupMutations } from "@features/violationReports/setup/hooks/useSetupMutations";
import { filterItems, itemRowBody } from "@features/violationReports/setup/lib/setupRules";
import { levelMapQueries, offenseItemQueries, offenseLevelQueries, violationTypeQueries } from "@features/violationReports/setup/queries";
import type { OffenseItemDto } from "@features/violationReports/setup/types";

/** Policy violations (offense items), filtered by violation and level. */
export function ItemsTab() {
  const items = offenseItemQueries.useList();
  const violations = violationTypeQueries.useList();
  const levels = offenseLevelQueries.useList();
  const levelMap = levelMapQueries.useList();
  const changes = useSetupMutations(offenseItemQueries);
  const dialog = useDisclosure<OffenseItemDto>();
  const [violationId, setViolationId] = useState(0);
  const [levelId, setLevelId] = useState(0);
  const options = (rows: typeof violations.data) => (rows ?? []).map((r) => ({ value: r.id, label: r.isActive ? r.name : `${r.name} (retired)` }));

  const actionsFor = (row: OffenseItemDto) =>
    setupActions("policy violation", row, {
      edit: () => dialog.open(row),
      reactivate: () => attempt(() => changes.update(row.id, itemRowBody(row, true)), "Reactivated policy violation."),
      retire: () => attempt(() => changes.retire(row.id), "Retired policy violation."),
    });

  return (
    <div className="space-y-3">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <p className="max-w-prose text-sm text-muted-foreground">
          The policy violations a supervisor ticks under a level. An item belongs to a violation and level that are mapped together;
          a level-wide {"\"Others\""} item has no violation and always asks for an explanation.
        </p>
        <Can permission="ovrsettings.create"><Button onClick={() => dialog.open()}>Add policy violation</Button></Can>
      </div>
      <SetupTable
        columns={itemColumns(actionsFor)}
        rows={items.data ? filterItems(items.data, violationId, levelId, "") : undefined}
        isLoading={items.isLoading}
        error={items.error}
        onRetry={() => void items.refetch()}
        what="the policy violations"
        search={(rows, needle) => filterItems(rows, 0, 0, needle)}
        emptyMessage="No policy violations for this filter."
        toolbar={(
          <>
            <PickFilter label="Violation" allLabel="All violations" value={violationId} options={options(violations.data)} onChange={setViolationId} />
            <PickFilter label="Offense level" allLabel="All levels" value={levelId} options={options(levels.data)} onChange={setLevelId} />
          </>
        )}
      />
      <ItemFormDialog
        open={dialog.isOpen} row={dialog.data} onClose={dialog.close}
        violations={violations.data ?? []} levels={levels.data ?? []} levelMap={levelMap.data ?? []}
      />
    </div>
  );
}
