import { useState } from "react";
import { ConfirmDialog } from "@shared/components/common/ConfirmDialog";
import { Checkbox } from "@shared/components/ui/checkbox";
import { Label } from "@shared/components/ui/label";
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from "@shared/components/ui/select";
import { usePermission } from "@shared/hooks/usePermission";
import { LoadError } from "@features/scorecards/components/LoadError";
import { attempt, useSetupMutations } from "@features/violationReports/setup/hooks/useSetupMutations";
import { pairKey, sanctionsOffered } from "@features/violationReports/setup/lib/setupRules";
import { levelMapQueries, sanctionMapQueries, sanctionTypeQueries } from "@features/violationReports/setup/queries";
import type { SanctionMapDto } from "@features/violationReports/setup/types";

/**
 * Sanction map: pick a violation and level pair that is mapped, tick the sanctions it offers. BR-OVR-001: a pair with no
 * sanction ticked offers ALL active sanctions. Unticking is a real delete, so it asks first.
 */
export function SanctionMapTab() {
  const pairs = levelMapQueries.useList();
  const sanctions = sanctionTypeQueries.useList();
  const rules = sanctionMapQueries.useList();
  const changes = useSetupMutations(sanctionMapQueries);
  const { has } = usePermission();
  const [picked, setPicked] = useState("");
  const [removing, setRemoving] = useState<SanctionMapDto | undefined>();
  const [busy, setBusy] = useState(false);
  const error = pairs.error ?? sanctions.error ?? rules.error;
  const canEdit = has("ovrsettings.create") && has("ovrsettings.delete");

  const pair = pairs.data?.find((p) => pairKey(p.violationTypeId, p.offenseLevelId) === picked);
  const offered = pair && sanctions.data && rules.data
    ? sanctionsOffered(rules.data, sanctions.data, pair.violationTypeId, pair.offenseLevelId)
    : undefined;

  async function confirmRemove() {
    if (!removing) return;
    setBusy(true);
    await attempt(() => changes.retire(removing.mapId), "Removed the sanction.");
    setBusy(false);
    setRemoving(undefined);
  }

  return (
    <div className="min-w-0 space-y-4">
      <p className="max-w-prose text-sm text-muted-foreground">
        Choose a violation and level, then tick the sanctions a report can offer for it. Only pairs mapped on the Violation {"×"} Level tab are listed.
      </p>
      {error ? <LoadError error={error} what="the sanction map" onRetry={() => { void pairs.refetch(); void sanctions.refetch(); void rules.refetch(); }} /> : null}
      <div className="max-w-md space-y-1.5">
        <Label htmlFor="sanction-map-pair">Violation and level</Label>
        <Select value={picked} onValueChange={setPicked}>
          <SelectTrigger id="sanction-map-pair"><SelectValue placeholder="Choose a pair" /></SelectTrigger>
          <SelectContent>
            {(pairs.data ?? []).map((p) => (
              <SelectItem key={p.mapId} value={pairKey(p.violationTypeId, p.offenseLevelId)}>{p.violationName} {"—"} {p.offenseLevelName}</SelectItem>
            ))}
          </SelectContent>
        </Select>
      </div>
      {pair && offered ? (
        <section aria-label={`Sanctions for ${pair.violationName}, ${pair.offenseLevelName}`} className="space-y-3 rounded-lg border p-4">
          <p role="status" className="text-sm">
            {offered.offersAll
              ? `No sanction is ticked for this pair, so a report offers all ${offered.names.length} active sanctions.`
              : `A report offers only the ticked sanctions: ${offered.names.join(", ") || "none are active"}.`}
          </p>
          <ul className="grid gap-2 sm:grid-cols-2">
            {(sanctions.data ?? []).map((s) => {
              const rule = rules.data?.find((r) => r.violationTypeId === pair.violationTypeId && r.offenseLevelId === pair.offenseLevelId && r.sanctionTypeId === s.id);
              const id = `sanction-rule-${s.id}`;
              return (
                <li key={s.id} className="flex items-center gap-2">
                  <Checkbox
                    id={id}
                    checked={rule !== undefined}
                    disabled={!canEdit || (!rule && !s.isActive)}
                    onCheckedChange={() => (rule
                      ? setRemoving(rule)
                      : void attempt(() => changes.create({ violationTypeId: pair.violationTypeId, offenseLevelId: pair.offenseLevelId, sanctionTypeId: s.id }), "Added the sanction."))}
                  />
                  <Label htmlFor={id}>{s.isActive ? s.name : `${s.name} (retired)`}</Label>
                </li>
              );
            })}
          </ul>
        </section>
      ) : null}
      <ConfirmDialog
        open={removing !== undefined}
        title="Remove this sanction?"
        description={removing ? `"${removing.sanctionName}" will no longer be offered for "${removing.violationName}" at "${removing.offenseLevelName}" on new reports.` : ""}
        confirmLabel="Remove"
        isPending={busy}
        onConfirm={() => void confirmRemove()}
        onCancel={() => !busy && setRemoving(undefined)}
      />
    </div>
  );
}
