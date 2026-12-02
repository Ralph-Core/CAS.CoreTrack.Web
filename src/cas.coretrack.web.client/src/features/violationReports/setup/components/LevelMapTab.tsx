import { useState } from "react";
import { ConfirmDialog } from "@shared/components/common/ConfirmDialog";
import { Checkbox } from "@shared/components/ui/checkbox";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@shared/components/ui/table";
import { usePermission } from "@shared/hooks/usePermission";
import { LoadError } from "@features/scorecards/components/LoadError";
import { attempt, useSetupMutations } from "@features/violationReports/setup/hooks/useSetupMutations";
import { levelMapQueries, offenseLevelQueries, violationTypeQueries } from "@features/violationReports/setup/queries";
import type { LevelMapDto } from "@features/violationReports/setup/types";

const label = (name: string, isActive: boolean) => (isActive ? name : `${name} (retired)`);

/**
 * Violation x Level: tick the levels a violation can be filed at. Unticking removes the pair for good (a real delete), so it
 * asks first; the server refuses while the pair still has policy violations or sanction rules. BR-OVR-001: a violation with
 * no level ticked offers every level.
 */
export function LevelMapTab() {
  const violations = violationTypeQueries.useList();
  const levels = offenseLevelQueries.useList();
  const map = levelMapQueries.useList();
  const changes = useSetupMutations(levelMapQueries);
  const { has } = usePermission();
  const [removing, setRemoving] = useState<LevelMapDto | undefined>();
  const [busy, setBusy] = useState(false);
  const error = violations.error ?? levels.error ?? map.error;
  const canEdit = has("ovrsettings.create") && has("ovrsettings.delete");

  async function confirmRemove() {
    if (!removing) return;
    setBusy(true);
    await attempt(() => changes.retire(removing.mapId), "Removed the pair.");
    setBusy(false);
    setRemoving(undefined);
  }

  return (
    <div className="min-w-0 space-y-3">
      <p className="max-w-prose text-sm text-muted-foreground">
        Tick the offense levels each violation can be filed at. A violation with no level ticked offers every level on the report.
      </p>
      {error ? <LoadError error={error} what="the violation and level map" onRetry={() => { void violations.refetch(); void levels.refetch(); void map.refetch(); }} /> : null}
      <div className="overflow-x-auto rounded-lg border">
        <Table>
          <caption className="sr-only">Offense levels offered for each violation</caption>
          <TableHeader>
            <TableRow>
              <TableHead scope="col">Violation</TableHead>
              {(levels.data ?? []).map((l) => <TableHead key={l.id} scope="col" className="text-center">{label(l.name, l.isActive)}</TableHead>)}
            </TableRow>
          </TableHeader>
          <TableBody>
            {(violations.data ?? []).map((v) => (
              <TableRow key={v.id}>
                <TableCell className="font-medium">{label(v.name, v.isActive)}</TableCell>
                {(levels.data ?? []).map((l) => {
                  const mapped = map.data?.find((m) => m.violationTypeId === v.id && m.offenseLevelId === l.id);
                  return (
                    <TableCell key={l.id} className="text-center">
                      <Checkbox
                        aria-label={`${v.name} at ${l.name}`}
                        checked={mapped !== undefined}
                        disabled={!canEdit || (!mapped && (!v.isActive || !l.isActive))}
                        onCheckedChange={() => (mapped
                          ? setRemoving(mapped)
                          : void attempt(() => changes.create({ violationTypeId: v.id, offenseLevelId: l.id }), "Mapped the pair."))}
                      />
                    </TableCell>
                  );
                })}
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </div>
      <ConfirmDialog
        open={removing !== undefined}
        title="Remove this pair?"
        description={removing ? `"${removing.violationName}" will no longer be offered at "${removing.offenseLevelName}" on new reports. Reports already saved keep it.` : ""}
        confirmLabel="Remove"
        isPending={busy}
        onConfirm={() => void confirmRemove()}
        onCancel={() => !busy && setRemoving(undefined)}
      />
    </div>
  );
}
