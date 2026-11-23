import { ACCESS_TYPE_CODES } from "@shared/coretrack/lib/accessTypes";
import type { SummaryTile } from "@shared/coretrack/components/SummaryTiles";
import type { HomeModuleDto, HomeTileDto } from "@features/dashboard/types";

/**
 * Agent view: the effective codes (narrowed by an Admin preview) are exactly AGENT.
 * Agents see the greeting, announcements and module rows only.
 */
export function isAgentView(effectiveCodes: readonly string[]): boolean {
  return effectiveCodes.length > 0 && effectiveCodes.every((c) => c === ACCESS_TYPE_CODES.Agent);
}

export function greeting(firstName: string): string {
  const name = firstName.trim();
  return name ? `Hi, ${name}! 👋` : "Hi! 👋";
}

/**
 * The greeting's sub-line. With no module built yet (every count null) there is no count to
 * claim, so a neutral line replaces "Nothing is waiting", which would read as a real 0.
 */
export function awaitingSummary(total: number, modules: readonly HomeModuleDto[]): string {
  if (modules.every((m) => m.awaitingCount === null)) return "Items waiting for your signature will show here.";
  if (total <= 0) return "Nothing is waiting on you right now.";
  return total === 1 ? "1 item is waiting on you." : `${total} items are waiting on you.`;
}

/** The parts of a menu node needed to collect its routes (structurally a UserSystemMenu). */
export interface MenuNode {
  path: string;
  subMenus: readonly MenuNode[];
}

function normalizePath(path: string): string {
  const trimmed = path.trim().toLowerCase();
  return trimmed.length > 1 ? trimmed.replace(/\/+$/, "") : trimmed;
}

/** Every route in the caller's menu tree; section rows ("#…") are headers, not routes. */
export function menuPaths(menus: readonly MenuNode[]): ReadonlySet<string> {
  const paths = new Set<string>();
  const visit = (nodes: readonly MenuNode[]) => {
    for (const node of nodes) {
      if (node.path && !node.path.startsWith("#")) paths.add(normalizePath(node.path));
      visit(node.subMenus);
    }
  };
  visit(menus);
  return paths;
}

/**
 * A row links only when its module is built (count not null) AND its route is in the caller's
 * menus; otherwise the link would open a page their access type does not grant.
 */
export function rowLink(module: HomeModuleDto, paths: ReadonlySet<string>): string | null {
  if (module.awaitingCount === null) return null;
  return paths.has(normalizePath(module.route)) ? module.route : null;
}

export function toSummaryTiles(tiles: readonly HomeTileDto[]): SummaryTile[] {
  return tiles.map((t) => ({ key: t.label, label: t.label, value: t.value }));
}

export function countLabel(count: number | null): string {
  return count === null ? "—" : String(count);
}
