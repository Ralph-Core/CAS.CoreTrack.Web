/**
 * The coaching checklists as the form holds them (BR-CCH-001, BR-CCH-002, BR-CCH-005): one flat row per offered
 * (category, item), so every "Others" text has a stable field path (`items.3.specifics`) that yup and the
 * server's 400s can both point at. Pure: no React.
 */
import { ApiError } from "@shared/api/httpClient";
import type {
  CoachingChecklistCategoryDto, CoachingFormDto, CoachingTickRequest,
} from "@features/coaching/types";

/** One offered checkbox on the form. */
export interface ChecklistItemValue {
  categoryId: number;
  categoryCode: string;
  categoryName: string;
  itemId: number;
  name: string;
  /** "Others": ticking it needs text (BR-CCH-002). */
  requiresExplanation: boolean;
  /** Recorded on the log but no longer offered (BR-CCH-005): shown so its tick can stay on edit. */
  retired: boolean;
  ticked: boolean;
  /** The "Others" text, plain text. */
  specifics: string;
}

const sameItem = (a: Pick<ChecklistItemValue, "categoryId" | "itemId">, b: Pick<ChecklistItemValue, "categoryId" | "itemId">) =>
  a.categoryId === b.categoryId && a.itemId === b.itemId;

/**
 * A new log's rows from `GET /form`, in category and item order. Ticks and text already on screen for an item the
 * new list also offers are kept (choosing another employee from the same department loses nothing).
 *
 * @example
 * itemsFromForm({ categories: [{ categoryId: 1, code: "FTC", name: "Follow Through Coaching", items: [{ itemId: 5, … }] }] }, [])
 * // → [{ categoryId: 1, categoryCode: "FTC", itemId: 5, ticked: false, specifics: "", retired: false, … }]
 */
export function itemsFromForm(form: CoachingFormDto, previous: readonly ChecklistItemValue[]): ChecklistItemValue[] {
  return form.categories.flatMap((category) =>
    category.items.map((item) => {
      const row: ChecklistItemValue = {
        categoryId: category.categoryId, categoryCode: category.code, categoryName: category.name,
        itemId: item.itemId, name: item.name, requiresExplanation: item.requiresExplanation,
        retired: false, ticked: false, specifics: "",
      };
      const kept = previous.find((p) => sameItem(p, row));
      return kept ? { ...row, ticked: kept.ticked, specifics: kept.specifics } : row;
    }),
  );
}

/**
 * An existing log's rows from its detail checklist: the items offered today plus every item it ticked, a retired
 * one included and marked (BR-CCH-005, ruling R8).
 */
export function itemsFromDetail(checklist: readonly CoachingChecklistCategoryDto[]): ChecklistItemValue[] {
  return checklist.flatMap((category) =>
    category.items.map((item) => ({
      categoryId: category.categoryId, categoryCode: category.code, categoryName: category.name,
      itemId: item.itemId, name: item.name, requiresExplanation: item.requiresExplanation,
      retired: !item.isActive || !category.isActive, ticked: item.isTicked, specifics: item.specifics ?? "",
    })),
  );
}

/** The rows of one category with their index in the flat list (the field path). */
export interface ChecklistGroup {
  categoryId: number;
  code: string;
  name: string;
  entries: { item: ChecklistItemValue; index: number }[];
}

/** The flat rows grouped back into their categories, order kept. */
export function groupChecklist(items: readonly ChecklistItemValue[]): ChecklistGroup[] {
  const groups: ChecklistGroup[] = [];
  items.forEach((item, index) => {
    let group = groups.find((g) => g.categoryId === item.categoryId);
    if (!group) {
      group = { categoryId: item.categoryId, code: item.categoryCode, name: item.categoryName, entries: [] };
      groups.push(group);
    }
    group.entries.push({ item, index });
  });
  return groups;
}

/**
 * The ticks to post, and for each posted tick the row it came from (`formIndexes[k]` is the row of `Ticks[k]`).
 * Text is sent only for an "Others" item (the server would not store it otherwise), trimmed.
 *
 * @example
 * toTicks([{ ticked: false, … }, { categoryId: 1, itemId: 9, ticked: true, requiresExplanation: true, specifics: " QA " }])
 * // → { ticks: [{ categoryId: 1, itemId: 9, specifics: "QA" }], formIndexes: [1] }
 */
export function toTicks(items: readonly ChecklistItemValue[]): { ticks: CoachingTickRequest[]; formIndexes: number[] } {
  const ticks: CoachingTickRequest[] = [];
  const formIndexes: number[] = [];
  items.forEach((item, index) => {
    if (!item.ticked) return;
    ticks.push({
      categoryId: item.categoryId,
      itemId: item.itemId,
      ...(item.requiresExplanation ? { specifics: item.specifics.trim() } : {}),
    });
    formIndexes.push(index);
  });
  return { ticks, formIndexes };
}

const TICK_KEY = /^Ticks\[(\d+)\](?:\.(Specifics))?$/i;

/**
 * The server's 400 keys for posted ticks, renamed to the form's rows so `applyServerErrors` can place them:
 * `Ticks[k].Specifics` → `items.{row}.specifics` (BR-CCH-002), `Ticks[k]` → `items.{row}.ticked` (an item no
 * longer offered, BR-CCH-005). Other keys and other errors pass through unchanged.
 *
 * @example
 * remapTickErrors(new ApiError("…", 400, { "Ticks[0].Specifics": ["Please specify."] }), [3]).errors
 * // → { "items.3.specifics": ["Please specify."] }
 */
export function remapTickErrors(error: unknown, formIndexes: readonly number[]): unknown {
  if (!(error instanceof ApiError) || !error.isValidation) return error;
  const errors: Record<string, string[]> = {};
  for (const [key, messages] of Object.entries(error.errors ?? {})) {
    const match = TICK_KEY.exec(key);
    const row = match ? formIndexes[Number(match[1])] : undefined;
    const renamed = row === undefined ? key : `items.${row}.${match?.[2] ? "specifics" : "ticked"}`;
    errors[renamed] = [...(errors[renamed] ?? []), ...messages];
  }
  return new ApiError(error.message, error.status, errors);
}

/** Every row's field paths, for `applyServerErrors`' list of fields the form has. */
export function checklistFieldNames(items: readonly ChecklistItemValue[]): string[] {
  return items.flatMap((_, index) => [`items.${index}.specifics`, `items.${index}.ticked`]);
}
