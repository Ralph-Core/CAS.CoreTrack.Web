import { ACCESS_TYPE_CODES } from "@shared/coretrack/lib/accessTypes";
import { HOME_TILE_KEYS, type HomeModuleDto, type HomeTileDto, type RecentActivityDto } from "@features/dashboard/types";

/**
 * Agent view: the effective codes (narrowed by an Admin preview) are exactly AGENT.
 * Agents see the greeting, announcements and module rows only. The server already sends them no
 * tiles and no Recent activity (BR-ACC-009); this check is defence in depth.
 */
export function isAgentView(effectiveCodes: readonly string[]): boolean {
  return effectiveCodes.length > 0 && effectiveCodes.every((c) => c === ACCESS_TYPE_CODES.Agent);
}

export function greeting(firstName: string): string {
  const name = firstName.trim();
  return name ? `Hi, ${name}! 👋` : "Hi! 👋";
}

/** The greeting sub-line in three parts, so the count can render bold. */
export interface AwaitingHeadline {
  lead: string;
  /** The count phrase ("5 documents"), or null when the line has no count. */
  bold: string | null;
  tail: string;
}

/**
 * The greeting's sub-line. With no module built yet (every count null or absent: the server omits
 * null properties, so `== null` throughout this file, never `=== null`) there is no count to
 * claim, so a neutral line replaces "no documents", which would read as a real 0.
 */
export function awaitingHeadline(total: number, modules: readonly HomeModuleDto[]): AwaitingHeadline {
  if (modules.every((m) => m.awaitingCount == null)) {
    return { lead: "Documents waiting for your signature will show here.", bold: null, tail: "" };
  }
  if (total <= 0) return { lead: "You have no documents waiting for your signature.", bold: null, tail: "" };
  return {
    lead: "You have ",
    bold: total === 1 ? "1 document" : `${total} documents`,
    tail: " waiting for your signature.",
  };
}

/** A module row's sentence under its title. */
export function rowSentence(count: number | null | undefined): string {
  if (count == null) return "Not available yet.";
  if (count <= 0) return "Nothing awaiting your signature.";
  return count === 1
    ? "You have 1 document awaiting your signature."
    : `You have ${count} documents awaiting your signature.`;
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
 * A row links only when its module is built (count present and not null) AND its My records route is in the
 * caller's menus; otherwise the link would open a page their access type does not grant.
 */
export function rowLink(module: HomeModuleDto, paths: ReadonlySet<string>): string | null {
  if (module.awaitingCount == null) return null;
  return paths.has(normalizePath(module.route)) ? module.route : null;
}

export type TileTone = "default" | "warning" | "success" | "danger";

/** The figure's colour (provisional; Ralph may restyle). A tile with no figure yet stays default. */
export function tileTone(tile: HomeTileDto): TileTone {
  if (tile.value == null) return "default";
  if (tile.key === HOME_TILE_KEYS.openPips) return tile.value > 0 ? "warning" : "default";
  if (tile.key === HOME_TILE_KEYS.policyAcknowledgement) {
    if (tile.value >= 80) return "success";
    return tile.value >= 50 ? "warning" : "danger";
  }
  return "default";
}

/** The figure as shown: "—" until a module feeds the tile (never 0 or 0%), "85%", "2". */
export function tileValueLabel(tile: HomeTileDto): string {
  if (tile.value == null) return "—";
  return tile.unit === "percent" ? `${tile.value}%` : String(tile.value);
}

/**
 * One Recent activity line. The subject's own act: "Carlo Mendoza acknowledged Coaching #39".
 * Someone else's act names them first: "Maria Santos created Performance Evaluation #21 for
 * Dana Lim" (open question (n)).
 */
export function activitySentence(item: RecentActivityDto): string {
  const what = `${item.action.toLowerCase()} ${item.moduleTitle} #${item.recordId}`;
  const actor = item.actorName?.trim();
  if (!actor || actor === item.subjectName) return `${item.subjectName} ${what}`;
  return `${actor} ${what} for ${item.subjectName}`;
}
