/**
 * BR-OVR-001 / BR-OVR-002 on the form, PURE (no React, no I/O): the ticks the form holds, the options each step
 * shows for a `GET /cascade` answer, and the rule that a tick no longer offered is dropped downstream. The server
 * computes the options (`OvrCascade.Options`: levels by ticked violation, items per ticked level, sanctions per
 * ticked pair, each falling back to "all" when unmapped) and checks every save again (`OvrCascade.Resolve`); this
 * file only follows its answer.
 *
 * On the edit page a tick already saved on the report ("kept") stays even when the setup no longer offers it
 * (Admin retired it): it shows as "No longer offered" and the server decides (ruling R14).
 */
import type { OvrCascadeDto, OvrCascadeRequest, OvrDetailDto, OvrOffenseTickRequest, OvrViolationTickRequest } from "@features/violationReports/types";

/** A ticked violation; `specifics` is the "Please specify:" text, sent only when `requiresExplanation`. */
export interface ViolationTick {
  violationTypeId: number;
  requiresExplanation: boolean;
  specifics: string;
}

/** A ticked policy violation (offense item) under its level. */
export interface OffenseItemTick {
  offenseItemId: number;
  offenseLevelId: number;
  requiresExplanation: boolean;
  specifics: string;
}

/** Every tick of the form; the arrays are posted in this order, so a 400 key's index is the form's index. */
export interface OvrTickValues {
  violations: ViolationTick[];
  offenseLevelIds: number[];
  offenseItems: OffenseItemTick[];
  sanctionTypeIds: number[];
}

export const NO_TICKS: OvrTickValues = { violations: [], offenseLevelIds: [], offenseItems: [], sanctionTypeIds: [] };

/** The ticks saved on the report being edited, with their saved names (BR-OVR-005). Empty on a new report. */
export interface KeptTicks {
  violations: ReadonlyMap<number, string>;
  levels: ReadonlyMap<number, string>;
  items: ReadonlyMap<number, { name: string; levelId: number }>;
  sanctions: ReadonlyMap<number, string>;
}

export const NO_KEPT: KeptTicks = { violations: new Map(), levels: new Map(), items: new Map(), sanctions: new Map() };

/** One checkbox of a step. `retired`: kept on the report but no longer offered. */
export interface TickOption {
  id: number;
  name: string;
  requiresExplanation: boolean;
  retired: boolean;
}

/** The "Policy Violation" list of one ticked level. */
export interface ItemGroup {
  levelId: number;
  levelName: string;
  options: TickOption[];
}

const sortedIds = (ids: readonly number[]) => [...ids].sort((a, b) => a - b);

/**
 * The query for `GET /cascade`, order-free so the same ticks always share one cache entry.
 *
 * @example
 * cascadeRequest({ violations: [{ violationTypeId: 3 }, { violationTypeId: 1 }], offenseLevelIds: [22], … })
 * // → { violationTypeIds: [1, 3], offenseLevelIds: [22] }
 */
export function cascadeRequest(ticks: OvrTickValues): OvrCascadeRequest {
  return {
    violationTypeIds: sortedIds(ticks.violations.map((v) => v.violationTypeId)),
    offenseLevelIds: sortedIds(ticks.offenseLevelIds),
  };
}

/**
 * The structural part of BR-OVR-001, needing no answer from the server: no violation ticked hides (and clears)
 * every later step; an unticked level clears its policy violations; no level ticked clears the sanctions.
 *
 * @example
 * structuralPrune({ violations: [], offenseLevelIds: [2], offenseItems: [{ offenseItemId: 9, offenseLevelId: 2, … }], sanctionTypeIds: [4] })
 * // → { violations: [], offenseLevelIds: [], offenseItems: [], sanctionTypeIds: [] }
 */
export function structuralPrune(ticks: OvrTickValues): OvrTickValues {
  if (ticks.violations.length === 0) return { ...NO_TICKS };
  const items = ticks.offenseItems.filter((item) => ticks.offenseLevelIds.includes(item.offenseLevelId));
  return {
    violations: ticks.violations,
    offenseLevelIds: ticks.offenseLevelIds,
    offenseItems: items,
    sanctionTypeIds: ticks.offenseLevelIds.length === 0 ? [] : ticks.sanctionTypeIds,
  };
}

/**
 * BR-OVR-001 "unticking a choice drops any downstream tick that is no longer offered": the ticks kept against
 * `cascade`, which MUST be the server's answer for exactly these ticks. A kept tick stays (ruling R14; the server
 * judges it); `requiresExplanation` follows the offered option.
 *
 * @example
 * // "House Rules" unticked: the answer no longer offers Extreme, so Extreme, its items and (no level left) the sanctions go.
 * pruneTicks({ violations: [V1], offenseLevelIds: [EXTREME], offenseItems: [ITEM_UNDER_EXTREME], sanctionTypeIds: [5] }, answer, NO_KEPT)
 * // → { violations: [V1], offenseLevelIds: [], offenseItems: [], sanctionTypeIds: [] }
 */
export function pruneTicks(ticks: OvrTickValues, cascade: OvrCascadeDto, kept: KeptTicks): OvrTickValues {
  const violationFlags = new Map(cascade.violations.map((v) => [v.violationTypeId, v.requiresExplanation]));
  const offeredLevels = new Set(cascade.offenseLevels.map((l) => l.offenseLevelId));
  const itemFlags = new Map(
    cascade.offenseItemGroups.flatMap((g) => g.items.map((i) => [`${g.offenseLevelId}:${i.offenseItemId}`, i.requiresExplanation] as const)),
  );
  const offeredSanctions = new Set(cascade.sanctions.map((s) => s.sanctionTypeId));

  const violations = ticks.violations
    .filter((v) => violationFlags.has(v.violationTypeId) || kept.violations.has(v.violationTypeId))
    .map((v) => ({ ...v, requiresExplanation: violationFlags.get(v.violationTypeId) ?? v.requiresExplanation }));
  const offenseLevelIds = ticks.offenseLevelIds.filter((id) => offeredLevels.has(id) || kept.levels.has(id));
  const offenseItems = ticks.offenseItems
    .filter((i) => itemFlags.has(`${i.offenseLevelId}:${i.offenseItemId}`) || kept.items.has(i.offenseItemId))
    .map((i) => ({ ...i, requiresExplanation: itemFlags.get(`${i.offenseLevelId}:${i.offenseItemId}`) ?? i.requiresExplanation }));
  const sanctionTypeIds = ticks.sanctionTypeIds.filter((id) => offeredSanctions.has(id) || kept.sanctions.has(id));

  return structuralPrune({ violations, offenseLevelIds, offenseItems, sanctionTypeIds });
}

/** True when both hold the same ticks, text and flags (so a prune that changes nothing writes nothing). */
export function sameTicks(a: OvrTickValues, b: OvrTickValues): boolean {
  return JSON.stringify(a) === JSON.stringify(b);
}

/** Kept ticks not in `offered` (by id), as "No longer offered" options, while still ticked. */
function retiredOptions(ticked: readonly number[], offered: readonly TickOption[], names: ReadonlyMap<number, string>): TickOption[] {
  return ticked
    .filter((id) => names.has(id) && !offered.some((o) => o.id === id))
    .map((id) => ({ id, name: names.get(id) ?? `#${id}`, requiresExplanation: false, retired: true }));
}

/** Step 1: every active violation (always shown), plus kept ones no longer offered. */
export function violationOptions(cascade: OvrCascadeDto | undefined, kept: KeptTicks, ticks: OvrTickValues): TickOption[] {
  const offered = (cascade?.violations ?? []).map((v) => ({
    id: v.violationTypeId, name: v.name, requiresExplanation: v.requiresExplanation, retired: false,
  }));
  const retired = retiredOptions(ticks.violations.map((v) => v.violationTypeId), offered, kept.violations).map((option) => ({
    ...option,
    requiresExplanation: ticks.violations.find((v) => v.violationTypeId === option.id)?.requiresExplanation ?? false,
  }));
  return [...offered, ...retired];
}

/** Step 2 (shown once a violation is ticked): the offered levels, plus kept ones no longer offered. */
export function levelOptions(cascade: OvrCascadeDto | undefined, kept: KeptTicks, ticks: OvrTickValues): TickOption[] {
  if (ticks.violations.length === 0) return [];
  const offered = (cascade?.offenseLevels ?? []).map((l) => ({ id: l.offenseLevelId, name: l.name, requiresExplanation: false, retired: false }));
  return [...offered, ...retiredOptions(ticks.offenseLevelIds, offered, kept.levels)];
}

/**
 * Step 3: one "Policy Violation" list per ticked level, in the level list's order. A level the answer has no group
 * for yet (just ticked, answer loading) gets an empty list.
 */
export function itemGroups(cascade: OvrCascadeDto | undefined, kept: KeptTicks, ticks: OvrTickValues): ItemGroup[] {
  const levels = levelOptions(cascade, kept, ticks).filter((level) => ticks.offenseLevelIds.includes(level.id));
  return levels.map((level) => {
    const group = cascade?.offenseItemGroups.find((g) => g.offenseLevelId === level.id);
    const offered = (group?.items ?? []).map((i) => ({ id: i.offenseItemId, name: i.name, requiresExplanation: i.requiresExplanation, retired: false }));
    const keptHere = new Map([...kept.items].filter(([, item]) => item.levelId === level.id).map(([id, item]) => [id, item.name]));
    const ticked = ticks.offenseItems.filter((i) => i.offenseLevelId === level.id);
    const retired = retiredOptions(ticked.map((i) => i.offenseItemId), offered, keptHere).map((option) => ({
      ...option,
      requiresExplanation: ticked.find((i) => i.offenseItemId === option.id)?.requiresExplanation ?? false,
    }));
    return { levelId: level.id, levelName: group?.offenseLevelName ?? level.name, options: [...offered, ...retired] };
  });
}

/** Step 4 (shown once a level is ticked): the offered sanctions, plus kept ones no longer offered. */
export function sanctionOptions(cascade: OvrCascadeDto | undefined, kept: KeptTicks, ticks: OvrTickValues): TickOption[] {
  if (ticks.offenseLevelIds.length === 0) return [];
  const offered = (cascade?.sanctions ?? []).map((s) => ({ id: s.sanctionTypeId, name: s.name, requiresExplanation: false, retired: false }));
  return [...offered, ...retiredOptions(ticks.sanctionTypeIds, offered, kept.sanctions)];
}

/** Ticks the violations to `nextIds` (in `options` order), keeping typed text; unticking clears later steps. */
export function setViolations(ticks: OvrTickValues, nextIds: readonly number[], options: readonly TickOption[]): OvrTickValues {
  const violations = options
    .filter((o) => nextIds.includes(o.id))
    .map((o) => ticks.violations.find((v) => v.violationTypeId === o.id) ?? { violationTypeId: o.id, requiresExplanation: o.requiresExplanation, specifics: "" });
  return structuralPrune({ ...ticks, violations });
}

/** Ticks the levels to `nextIds`; an unticked level's policy violations go with it (BR-OVR-001). */
export function setLevels(ticks: OvrTickValues, nextIds: readonly number[]): OvrTickValues {
  return structuralPrune({ ...ticks, offenseLevelIds: [...nextIds] });
}

/** Ticks one level's policy violations to `nextIds`, keeping typed text and the other levels' ticks. */
export function setGroupItems(ticks: OvrTickValues, group: ItemGroup, nextIds: readonly number[]): OvrTickValues {
  const others = ticks.offenseItems.filter((i) => i.offenseLevelId !== group.levelId);
  const mine = group.options
    .filter((o) => nextIds.includes(o.id))
    .map((o) => ticks.offenseItems.find((i) => i.offenseItemId === o.id && i.offenseLevelId === group.levelId)
      ?? { offenseItemId: o.id, offenseLevelId: group.levelId, requiresExplanation: o.requiresExplanation, specifics: "" });
  return { ...ticks, offenseItems: [...others, ...mine] };
}

export function setSanctions(ticks: OvrTickValues, nextIds: readonly number[]): OvrTickValues {
  return { ...ticks, sanctionTypeIds: [...nextIds] };
}

/**
 * Ruling R14: the ticked levels with no policy violation ticked under them (the server refuses them, 400 on
 * `OffenseLevelIds[i]`), as indexes into `offenseLevelIds`.
 *
 * @example
 * levelsWithoutItem({ offenseLevelIds: [2, 3], offenseItems: [{ offenseItemId: 9, offenseLevelId: 2, … }], … }) // → [1]
 */
export function levelsWithoutItem(ticks: Pick<OvrTickValues, "offenseLevelIds" | "offenseItems">): number[] {
  return ticks.offenseLevelIds.flatMap((id, index) => (ticks.offenseItems.some((i) => i.offenseLevelId === id) ? [] : [index]));
}

/** The ticks as posted: text only on a "Please specify:" tick, trimmed (the server drops any other). */
export function toTickRequests(ticks: OvrTickValues): {
  violations: OvrViolationTickRequest[];
  offenseLevelIds: number[];
  offenseItems: OvrOffenseTickRequest[];
  sanctionTypeIds: number[];
} {
  return {
    violations: ticks.violations.map((v) => ({
      violationTypeId: v.violationTypeId, ...(v.requiresExplanation ? { specifics: v.specifics.trim() } : {}),
    })),
    offenseLevelIds: [...ticks.offenseLevelIds],
    offenseItems: ticks.offenseItems.map((i) => ({
      offenseItemId: i.offenseItemId, ...(i.requiresExplanation ? { specifics: i.specifics.trim() } : {}),
    })),
    sanctionTypeIds: [...ticks.sanctionTypeIds],
  };
}

/**
 * The edit form's starting ticks. The detail carries no "Please specify" flag, so a saved text marks the tick as
 * one until the cascade answer gives the real flag (`pruneTicks`).
 */
export function ticksFromDetail(record: Pick<OvrDetailDto, "violations" | "offenseLevels" | "offenseItems" | "sanctions">): OvrTickValues {
  return {
    violations: record.violations.map((v) => ({
      violationTypeId: v.violationTypeId, requiresExplanation: v.specifics != null, specifics: v.specifics ?? "",
    })),
    offenseLevelIds: record.offenseLevels.map((l) => l.offenseLevelId),
    offenseItems: record.offenseItems.map((i) => ({
      offenseItemId: i.offenseItemId, offenseLevelId: i.offenseLevelId ?? 0, requiresExplanation: i.specifics != null, specifics: i.specifics ?? "",
    })),
    sanctionTypeIds: record.sanctions.map((s) => s.sanctionTypeId),
  };
}

/** The report's saved ticks and names, for the edit page (ruling R14). */
export function keptFromDetail(record: Pick<OvrDetailDto, "violations" | "offenseLevels" | "offenseItems" | "sanctions">): KeptTicks {
  return {
    violations: new Map(record.violations.map((v) => [v.violationTypeId, v.violationName ?? `#${v.violationTypeId}`])),
    levels: new Map(record.offenseLevels.map((l) => [l.offenseLevelId, l.offenseLevelName ?? `#${l.offenseLevelId}`])),
    items: new Map(record.offenseItems.map((i) => [i.offenseItemId, { name: i.offenseName ?? `#${i.offenseItemId}`, levelId: i.offenseLevelId ?? 0 }])),
    sanctions: new Map(record.sanctions.map((s) => [s.sanctionTypeId, s.sanctionName ?? `#${s.sanctionTypeId}`])),
  };
}
