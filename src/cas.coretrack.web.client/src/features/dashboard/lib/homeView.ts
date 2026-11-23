import { ACCESS_TYPE_CODES } from "@shared/coretrack/lib/accessTypes";
import type { SummaryTile } from "@shared/coretrack/components/SummaryTiles";
import type { HomeTileDto } from "@features/dashboard/types";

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

export function awaitingSummary(total: number): string {
  if (total <= 0) return "Nothing is waiting on you right now.";
  return total === 1 ? "1 item is waiting on you." : `${total} items are waiting on you.`;
}

export function toSummaryTiles(tiles: readonly HomeTileDto[]): SummaryTile[] {
  return tiles.map((t) => ({ key: t.label, label: t.label, value: t.value }));
}

export function countLabel(count: number | null): string {
  return count === null ? "—" : String(count);
}
