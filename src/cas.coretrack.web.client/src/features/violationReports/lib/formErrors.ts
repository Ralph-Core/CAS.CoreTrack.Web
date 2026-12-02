/**
 * The server's 400 keys for an OVR save, renamed to the form's field paths so `applyServerErrors` can place them.
 * The ticks are posted in the form's order (`toTickRequests`), so the index in a key is the form's index. Pure.
 */
import { ApiError } from "@shared/api/httpClient";
import type { OvrTickValues } from "@features/violationReports/lib/cascade";

const RULES: readonly [RegExp, (index: string) => string][] = [
  [/^Violations\[(\d+)\]\.Specifics$/i, (i) => `violations.${i}.specifics`],
  [/^Violations\[(\d+)\]$/i, (i) => `violations.${i}.violationTypeId`],
  [/^OffenseLevelIds\[(\d+)\]$/i, (i) => `offenseLevelIds.${i}`],
  [/^OffenseItems\[(\d+)\]\.Specifics$/i, (i) => `offenseItems.${i}.specifics`],
  [/^OffenseItems\[(\d+)\]$/i, (i) => `offenseItems.${i}.offenseItemId`],
  [/^SanctionTypeIds\[(\d+)\]$/i, (i) => `sanctionTypeIds.${i}`],
  // BR-OVR-002: the team leads travel as one list; its messages belong to the first picker.
  [/^TeamLeadIds$/i, () => "teamLead1Id"],
];

/**
 * @example
 * remapOvrErrors(new ApiError("…", 400, { "OffenseItems[1].Specifics": ["Please specify."], TeamLeadIds: ["Team Lead is required"] })).errors
 * // → { "offenseItems.1.specifics": ["Please specify."], teamLead1Id: ["Team Lead is required"] }
 */
export function remapOvrErrors(error: unknown): unknown {
  if (!(error instanceof ApiError) || !error.isValidation) return error;
  const errors: Record<string, string[]> = {};
  for (const [key, messages] of Object.entries(error.errors ?? {})) {
    const rule = RULES.map(([pattern, rename]) => [pattern.exec(key), rename] as const).find(([match]) => match);
    const renamed = rule ? rule[1](rule[0]![1] ?? "") : key;
    errors[renamed] = [...(errors[renamed] ?? []), ...messages];
  }
  return new ApiError(error.message, error.status, errors);
}

/** Every tick's field paths, for `applyServerErrors`' list of fields the form has. */
export function tickFieldNames(ticks: OvrTickValues): string[] {
  return [
    ...ticks.violations.flatMap((_, i) => [`violations.${i}.specifics`, `violations.${i}.violationTypeId`]),
    ...ticks.offenseLevelIds.map((_, i) => `offenseLevelIds.${i}`),
    ...ticks.offenseItems.flatMap((_, i) => [`offenseItems.${i}.specifics`, `offenseItems.${i}.offenseItemId`]),
    ...ticks.sanctionTypeIds.map((_, i) => `sanctionTypeIds.${i}`),
  ];
}

/** True for a 400 that says a tick is no longer offered (the setup changed while the form was open). */
export function isStaleTick(error: unknown): boolean {
  return error instanceof ApiError
    && error.isValidation
    && Object.keys(error.errors ?? {}).some((key) => /^(Violations|OffenseLevelIds|OffenseItems|SanctionTypeIds)\[\d+\]$/i.test(key));
}
