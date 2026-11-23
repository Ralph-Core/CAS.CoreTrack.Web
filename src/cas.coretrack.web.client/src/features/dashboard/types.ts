/** Mirrors the server's HomeDto (GET /api/dashboard/home). */

/** DashboardTileKeys on the server. */
export type HomeTileKey = "awaiting" | "open-pips" | "violations-30-days" | "policy-acknowledgement";

/** DashboardTileUnits on the server: `percent` values are 0-100. */
export type HomeTileUnit = "count" | "percent";

export interface HomeTileDto {
  /** One of HomeTileKey; typed as string so an unknown key from a newer server still renders. */
  key: string;
  label: string;
  /** null: no module feeds this tile yet, so it shows an em dash (never 0 or 0%). */
  value: number | null;
  unit: HomeTileUnit;
  /** The line under the figure, or null for none. */
  hint: string | null;
}

export interface HomeModuleDto {
  key: string;
  /** The short module name (e.g. "Coaching"), as Recent activity's moduleTitle. */
  title: string;
  /** The row heading: the module's "My records" page title (e.g. "Coaching Records"). */
  recordsTitle: string;
  /** null: no source yet, so the row reads "Not available yet." and is not a link. 0 is a real count. */
  awaitingCount: number | null;
  /** The module's "My records" page. */
  route: string;
}

export interface RecentActivityDto {
  /** Module key. */
  module: string;
  moduleTitle: string;
  recordId: number;
  subjectName: string;
  action: string;
  /** Manila wall-clock time without an offset (ADR 0009). */
  at: string;
}

export interface HomeDto {
  firstName: string;
  awaitingTotal: number;
  /** Empty for an agent-only caller (BR-ACC-009). */
  tiles: HomeTileDto[];
  modules: HomeModuleDto[];
  /** Empty for an agent-only caller (BR-ACC-009). */
  recent: RecentActivityDto[];
}
