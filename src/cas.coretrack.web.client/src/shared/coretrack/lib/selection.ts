/**
 * Multi-select helpers for check tiles. Pure.
 */

/**
 * Turns `value` on or off and returns the selection in the options' order (so the saved
 * value does not depend on click order). Values not among the options are dropped.
 *
 * @example
 * const order = ["a", "b", "c"];
 * toggleSelection(order, ["c"], "a", true)  // → ["a", "c"]
 * toggleSelection(order, ["a", "c"], "a", false) // → ["c"]
 * toggleSelection(order, ["x"], "b", true)  // → ["b"]
 */
export function toggleSelection(
  order: readonly string[],
  selected: readonly string[],
  value: string,
  on: boolean,
): string[] {
  const next = new Set(selected);
  if (on) next.add(value);
  else next.delete(value);
  return order.filter((option) => next.has(option));
}
