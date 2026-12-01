/** Picker-list helpers for the upload and Add Employee dialogs. Pure. */
import type { DropDownDto } from "@shared/types/api.types";

/**
 * Options whose name contains every word of `query` (case-insensitive), in their order.
 *
 * @example
 * filterOptions([{ id: 1, name: "Juan Dela Cruz" }, { id: 2, name: "Ana Reyes" }], "cruz j") // → [{ id: 1, … }]
 * filterOptions(options, "  ") // → options
 */
export function filterOptions(options: readonly DropDownDto[], query: string): DropDownDto[] {
  const words = query.trim().toLowerCase().split(/\s+/).filter(Boolean);
  if (words.length === 0) return [...options];
  return options.filter((option) => {
    const name = option.name.toLowerCase();
    return words.every((word) => name.includes(word));
  });
}

/**
 * Turns `id` on or off, keeping the selection in the options' order. Ids no longer offered are kept (the caller
 * prunes them with `keepOffered` once the lists have loaded).
 *
 * @example
 * toggleId([3, 1, 2], [2], 1, true)  // → [1, 2]
 * toggleId([3, 1, 2], [1, 2], 1, false) // → [2]
 */
export function toggleId(order: readonly number[], selected: readonly number[], id: number, on: boolean): number[] {
  const next = new Set(selected);
  if (on) next.add(id);
  else next.delete(id);
  const ordered = order.filter((value) => next.has(value));
  return [...ordered, ...[...next].filter((value) => !order.includes(value))];
}

/**
 * The chosen ids still offered (a narrower department choice drops its business units and employees). Returns the
 * same array when nothing changes, so a form value is not rewritten needlessly.
 *
 * @example
 * keepOffered([1, 2, 3], [{ id: 1, name: "a" }, { id: 3, name: "c" }]) // → [1, 3]
 * const same = [1]; keepOffered(same, [{ id: 1, name: "a" }]) === same  // → true
 */
export function keepOffered(selected: readonly number[], options: readonly DropDownDto[]): readonly number[] {
  const offered = new Set(options.map((option) => option.id));
  const kept = selected.filter((id) => offered.has(id));
  return kept.length === selected.length ? selected : kept;
}

/**
 * A picker's label as the object of "Could not load …".
 *
 * @example
 * pickerSubject("Select Departments")                  // → "the departments"
 * pickerSubject("Select Business Units (optional)")    // → "the business units"
 */
export function pickerSubject(label: string): string {
  return label.replace(/\s*\(optional\)$/i, "").replace(/^Select\s+/i, "the ").toLowerCase();
}
