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
  /**
   * Safe in a read-only view (View, Download, Preview). Every action runs code that may change
   * data, so it counts as a write and is left out while the view is read-only (preview, HR
   * view-only) unless it is flagged `readonly: true`. Forgetting the flag hides a harmless
   * action; it never offers a write. Ignored on destructive actions.
   */
  readonly?: boolean;
  /** Removes or cancels something. Always a write; listed last, after a divider, in red. */
  destructive?: boolean;
}

export interface RowActionContext {
  /** The row's status, e.g. "Pending". `undefined`/`null` passes only actions without `statuses`. */
  status?: string | null;
  /** True while previewing a role or in HR view-only mode: every write action is left out. */
  readOnly?: boolean;
}

/** True unless the action is flagged `readonly: true` (destructive actions are always writes). */
export function isWriteAction(action: RowActionRule): boolean {
  return action.destructive === true || action.readonly !== true;
}

/** True when `action` applies to a row in `ctx`. */
export function isRowActionVisible(action: RowActionRule, ctx: RowActionContext = {}): boolean {
  if (action.when === false) return false;
  if (ctx.readOnly && isWriteAction(action)) return false;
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
 *   { id: "view", readonly: true },
 *   { id: "edit", statuses: ["Pending"] },
 *   { id: "download", readonly: true },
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
 * visibleRowActions([{ id: "delete", destructive: true }, { id: "view", readonly: true }], {})
 * // → [view, delete]
 */
export function visibleRowActions<T extends RowActionRule>(
  actions: readonly T[],
  ctx: RowActionContext = {},
): T[] {
  const { main, destructive } = groupRowActions(actions, ctx);
  return [...main, ...destructive];
}

export interface ConfirmWording {
  title?: string;
  description?: string;
  confirmLabel?: string;
}

/**
 * The confirm dialog's text. Destructive actions get the old portal's delete wording; any other
 * confirmed action gets neutral text (never "Yes, Delete it!"). Given wording always wins.
 *
 * @example
 * confirmWording({ label: "Delete", destructive: true }, "Record #31")
 * // → { title: "Are you sure?", description: "This record will be removed and will no longer be available.",
 * //     confirmLabel: "Yes, Delete it!" }
 * confirmWording({ label: "Send reminder", confirm: {} }, "Record #31")
 * // → { title: "Are you sure?", description: "Send reminder for Record #31?", confirmLabel: "Confirm" }
 */
export function confirmWording(
  action: { label: string; destructive?: boolean; confirm?: ConfirmWording },
  menuLabel: string,
): Required<ConfirmWording> {
  const destructive = action.destructive === true;
  return {
    title: action.confirm?.title ?? "Are you sure?",
    description:
      action.confirm?.description ??
      (destructive ? "This record will be removed and will no longer be available." : `${action.label} for ${menuLabel}?`),
    confirmLabel: action.confirm?.confirmLabel ?? (destructive ? "Yes, Delete it!" : "Confirm"),
  };
}
