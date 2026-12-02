import type {
  LevelMapDto, OffenseItemBody, OffenseItemDto, SanctionMapDto, SetupListBody, SetupListDto, SetupListKind,
} from "@features/violationReports/setup/types";

/** What each of the three simple lists is called and which optional fields it has. */
export const LIST_KINDS: Record<SetupListKind, {
  title: string; singular: string; hasDescription: boolean; hasExplanation: boolean; hint: string;
}> = {
  "violation-types": {
    title: "Violation types", singular: "violation type", hasDescription: true, hasExplanation: true,
    hint: "The violations a report can be filed under. One that asks for an explanation shows a \"please specify\" box on the report.",
  },
  "offense-levels": {
    title: "Offense levels", singular: "offense level", hasDescription: false, hasExplanation: false,
    hint: "How serious an offense is. A level is offered for a violation only when the pair is mapped (Violation × Level tab).",
  },
  "sanction-types": {
    title: "Sanctions", singular: "sanction", hasDescription: true, hasExplanation: false,
    hint: "The sanctions a supervisor can pick. Which ones are offered for a violation and level is set on the Sanction map tab.",
  },
};

/** Shared wording of the confirm before a retire or a map removal (BR-SIG-004). */
export const retireWording = (singular: string, name: string) => ({
  title: `Retire this ${singular}?`,
  description: `"${name}" will be removed and will no longer be available on new reports. Reports already saved keep it.`,
  confirmLabel: "Retire",
});

/** The pair (violation, level) as one key. */
export const pairKey = (violationId: number, levelId: number) => `${violationId}:${levelId}`;

/** BR-OVR-006: a violation may be empty only for a level-wide "Others" item that asks for an explanation. */
export function itemViolationProblem(violationTypeId: number | null, requiresExplanation: boolean): string | null {
  if (violationTypeId !== null || requiresExplanation) return null;
  return "Choose the violation, or tick \"Asks for an explanation\" for a level-wide Others item.";
}

export function isPairMapped(map: readonly LevelMapDto[], violationId: number, levelId: number): boolean {
  return map.some((m) => m.violationTypeId === violationId && m.offenseLevelId === levelId);
}

/** BR-OVR-001: what a report offers for a pair: the ruled sanctions, or ALL active ones when the pair has no rule on an active sanction (as OvrCascade.SanctionsFor). */
export function sanctionsOffered(
  rules: readonly SanctionMapDto[], sanctions: readonly SetupListDto[], violationId: number, levelId: number,
): { offersAll: boolean; names: string[] } {
  const ruled = rules.filter((r) => r.violationTypeId === violationId && r.offenseLevelId === levelId);
  const active = sanctions.filter((s) => s.isActive);
  const ruledActive = active.filter((s) => ruled.some((r) => r.sanctionTypeId === s.id));
  if (ruledActive.length === 0) return { offersAll: true, names: active.map((s) => s.name) };
  return { offersAll: false, names: ruledActive.map((s) => s.name) };
}

/** Request body of a simple list: only the fields the kind has; blank description is sent as null. */
export function listBody(
  kind: SetupListKind,
  v: { code: string; name: string; description?: string | null; requiresExplanation?: boolean; displayOrder?: number | null },
  isActive?: boolean,
): SetupListBody {
  const spec = LIST_KINDS[kind];
  const body: SetupListBody = { code: v.code.trim(), name: v.name.trim(), displayOrder: v.displayOrder ?? null };
  if (spec.hasDescription) body.description = v.description?.trim() || null;
  if (spec.hasExplanation) body.requiresExplanation = v.requiresExplanation === true;
  if (isActive !== undefined) body.isActive = isActive;
  return body;
}

export function itemBody(
  v: { violationTypeId: number | null; offenseLevelId: number; code: string; name: string; description?: string | null; requiresExplanation: boolean; displayOrder?: number | null },
  isActive?: boolean,
): OffenseItemBody {
  const body: OffenseItemBody = {
    violationTypeId: v.violationTypeId, offenseLevelId: v.offenseLevelId, code: v.code.trim(), name: v.name.trim(),
    description: v.description?.trim() || null, requiresExplanation: v.requiresExplanation, displayOrder: v.displayOrder ?? null,
  };
  if (isActive !== undefined) body.isActive = isActive;
  return body;
}

/** The current row as an update body (used to reactivate with nothing else changed). */
export const listRowBody = (kind: SetupListKind, row: SetupListDto, isActive: boolean) => listBody(kind, row, isActive);
export const itemRowBody = (row: OffenseItemDto, isActive: boolean) =>
  itemBody({ ...row, violationTypeId: row.violationTypeId ?? null, offenseLevelId: row.offenseLevelId ?? 0 }, isActive);

/** Items filtered by the Items tab's pickers (0 = all). */
export function filterItems(items: readonly OffenseItemDto[], violationId: number, levelId: number, search: string): OffenseItemDto[] {
  const needle = search.trim().toLowerCase();
  return items.filter((i) =>
    (violationId === 0 || i.violationTypeId === violationId)
    && (levelId === 0 || i.offenseLevelId === levelId)
    && (needle === "" || [i.code, i.name, i.violationName, i.offenseLevelName].some((t) => t?.toLowerCase().includes(needle))));
}

export function filterList(rows: readonly SetupListDto[], search: string): SetupListDto[] {
  const needle = search.trim().toLowerCase();
  return needle === "" ? [...rows] : rows.filter((r) => [r.code, r.name, r.description].some((t) => t?.toLowerCase().includes(needle)));
}
