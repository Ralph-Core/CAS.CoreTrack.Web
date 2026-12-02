import { useEffect, useMemo } from "react";
import { useWatch, type UseFormReturn } from "react-hook-form";
import {
  cascadeRequest, itemGroups, levelOptions, pruneTicks, sameTicks, sanctionOptions, setGroupItems, setLevels, setSanctions,
  setViolations, violationOptions, type ItemGroup, type KeptTicks, type OvrTickValues,
} from "@features/violationReports/lib/cascade";
import { useOvrCascade } from "@features/violationReports/queries";
import type { OvrContentValues } from "@features/violationReports/schema";

const TICK_FIELDS = ["violations", "offenseLevelIds", "offenseItems", "sanctionTypeIds"] as const;

function ticksOf(form: UseFormReturn<OvrContentValues>): OvrTickValues {
  const [violations, offenseLevelIds, offenseItems, sanctionTypeIds] = form.getValues([...TICK_FIELDS]);
  return { violations, offenseLevelIds, offenseItems, sanctionTypeIds };
}

/** Writes the ticks that changed; after a submit the tick fields are validated again, else old errors go. */
function writeTicks(form: UseFormReturn<OvrContentValues>, next: OvrTickValues, dirty: boolean) {
  const current = ticksOf(form);
  if (sameTicks(current, next)) return;
  for (const name of TICK_FIELDS) {
    if (JSON.stringify(current[name]) !== JSON.stringify(next[name])) form.setValue(name, next[name] as never, { shouldDirty: dirty });
  }
  if (form.formState.isSubmitted) void form.trigger([...TICK_FIELDS]);
  else form.clearErrors([...TICK_FIELDS]);
}

/**
 * BR-OVR-001 on a form: the ticks, the options of each step from `GET /cascade` for those ticks, and the tick
 * handlers. Each tick change asks the server again; when its answer for exactly the ticks on screen arrives, the
 * downstream ticks it no longer offers are dropped (`pruneTicks`; ruling R14 keeps the report's own ticks on edit).
 * Unticking a violation or level clears what hangs under it at once, before the answer.
 */
export function useOvrTickCascade(form: UseFormReturn<OvrContentValues>, kept: KeptTicks) {
  const [violations, offenseLevelIds, offenseItems, sanctionTypeIds] = useWatch({ control: form.control, name: [...TICK_FIELDS] });
  const ticks = useMemo<OvrTickValues>(
    () => ({ violations, offenseLevelIds, offenseItems, sanctionTypeIds }),
    [violations, offenseLevelIds, offenseItems, sanctionTypeIds],
  );
  const cascade = useOvrCascade(cascadeRequest(ticks));
  const settled = cascade.isPlaceholderData ? undefined : cascade.data;

  useEffect(() => {
    if (settled) writeTicks(form, pruneTicks(ticksOf(form), settled, kept), false);
  }, [settled, kept, form]);

  const data = cascade.data;
  const violationList = violationOptions(data, kept, ticks);

  return {
    ticks,
    violationOptions: violationList,
    levelOptions: levelOptions(data, kept, ticks),
    itemGroups: itemGroups(data, kept, ticks),
    sanctionOptions: sanctionOptions(data, kept, ticks),
    /** The first answer is still loading (nothing to show yet). */
    isLoading: cascade.isLoading,
    /** An answer for newer ticks is on its way; the lists on screen are the previous answer. */
    isUpdating: cascade.isPlaceholderData,
    error: cascade.isError ? cascade.error : null,
    retry: () => void cascade.refetch(),
    tickViolations: (ids: number[]) => writeTicks(form, setViolations(ticksOf(form), ids, violationList), true),
    tickLevels: (ids: number[]) => writeTicks(form, setLevels(ticksOf(form), ids), true),
    tickItems: (group: ItemGroup, ids: number[]) => writeTicks(form, setGroupItems(ticksOf(form), group, ids), true),
    tickSanctions: (ids: number[]) => writeTicks(form, setSanctions(ticksOf(form), ids), true),
  };
}

export type OvrTickCascade = ReturnType<typeof useOvrTickCascade>;
