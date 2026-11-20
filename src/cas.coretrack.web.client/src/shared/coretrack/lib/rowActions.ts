/**
 * Which row-menu actions to offer, and in what order. Pure: no React, no permissions
 * lookup, no clock. The page (or RowActionsMenu) supplies every flag; the server is still
 * the gate, so this only avoids offering buttons that would fail.
 */

/** Record status as stored on the record (BR-SIG-005). Modules with other workflows pass their own strings. */
export type RecordStatus = "Pending" | "Completed";

export interface RowActionRule {
  /** Offered only while the row's status is one of these. Omit to offer for every status. */
  statuses?: readonly string[];
  /** A page-computed gate such as `canEdit` or a permission check. `false` leaves the action out. Default `true`. */
  when?: boolean;
  /** Changes data (edit, sign, delete...). Left out while the view is read-only (preview, HR view-only). */
  write?: boolean;
  /** Removes or cancels something. Always a write; listed last, after a divider, in red. */
  destructive?: boolean;
}

export interface RowActionContext {
  /** The row's status, e.g. "Pending". `undefined`/`null` passes only actions without `statuses`. */
  status?: string | null;
  /** True while previewing a role or in HR view-only mode: every write action is left out. */
  readOnly?: boolean;
}

/** True when `action` applies to a row in `ctx`. */
export function isRowActionVisible(action: RowActionRule, ctx: RowActionContext = {}): boolean {
  if (action.when === false) return false;
  if (ctx.readOnly && (action.write || action.destructive)) return false;
  if (action.statuses) {
    if (ctx.status == null) return false;
    if (!action.statuses.includes(ctx.status)) return false;
  }
  return true;
}

/**
 * Filters actions to those that apply, then splits them into the main group and the
 * destructive group (shown last, after a divider). Order inside each group is kept.
 *
 * @example
 * const actions = [
 *   { id: "delete", destructive: true, statuses: ["Pending"] },
 *   { id: "view" },
 *   { id: "edit", write: true, statuses: ["Pending"] },
 *   { id: "download" },
 * ];
 * groupRowActions(actions, { status: "Pending" })
 * // → { main: [view, edit, download], destructive: [delete] }
 * groupRowActions(actions, { status: "Completed" })
 * // → { main: [view, download], destructive: [] }
 * groupRowActions(actions, { status: "Pending", readOnly: true })
 * // → { main: [view, download], destructive: [] }
 */
export function groupRowActions<T extends RowActionRule>(
  actions: readonly T[],
  ctx: RowActionContext = {},
): { main: T[]; destructive: T[] } {
  const main: T[] = [];
  const destructive: T[] = [];
  for (const action of actions) {
    if (!isRowActionVisible(action, ctx)) continue;
    (action.destructive ? destructive : main).push(action);
  }
  return { main, destructive };
}

/**
 * The flat, ordered list: applicable actions with destructive ones moved to the end.
 *
 * @example
 * visibleRowActions([{ id: "delete", destructive: true }, { id: "view" }], {})
 * // → [view, delete]
 */
export function visibleRowActions<T extends RowActionRule>(
  actions: readonly T[],
  ctx: RowActionContext = {},
): T[] {
  const { main, destructive } = groupRowActions(actions, ctx);
  return [...main, ...destructive];
}
