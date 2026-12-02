export type SetupTab = "violation-types" | "offense-levels" | "items" | "sanction-types" | "level-map" | "sanction-map";

export const SETUP_TABS: readonly { key: SetupTab; label: string }[] = [
  { key: "violation-types", label: "Violation types" },
  { key: "offense-levels", label: "Offense levels" },
  { key: "items", label: "Policy violations" },
  { key: "sanction-types", label: "Sanctions" },
  { key: "level-map", label: "Violation × Level" },
  { key: "sanction-map", label: "Sanction map" },
];

/** The tab named in `?tab=`, or the first one. */
export function tabFrom(value: string | null): SetupTab {
  return SETUP_TABS.find((t) => t.key === value)?.key ?? "violation-types";
}
