export const ROUTES = {
  dashboard: "/",
  categories: "/categories",
  items: "/items",
  systemConfiguration: "/system-configuration",
  /** Placeholder until Plan 13 (Executive view). */
  executive: "/executive",
  unauthorized: "/unauthorized",
} as const;

/**
 * Breadcrumb labels, keyed by path. Kept separate from ROUTES so the shape
 * generate-module.mjs patches stays a plain path map; the generator appends
 * to both. A path with no entry falls back to a title-cased segment, so a
 * missing label degrades to something readable rather than blank.
 */
export const ROUTE_TITLES: Record<string, string> = {
  "/": "Dashboard",
  "/categories": "Categories",
  "/items": "Items",
  "/system-configuration": "System Configuration",
  "/executive": "Executive view",
};
