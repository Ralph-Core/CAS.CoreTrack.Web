import type { ComponentType } from "react";
import {
  IconAlertOctagon,
  IconCalendarCheck,
  IconChartArrowsVertical,
  IconFileText,
  IconGauge,
  IconMessageCircle,
  IconReportAnalytics,
  IconScale,
  IconSignature,
  IconTrendingUp,
} from "@tabler/icons-react";
import type { RecentActivityDto } from "@features/dashboard/types";

type Icon = ComponentType<{ className?: string }>;

/** Summary tile icons by tile key (top-right of each tile). */
export const TILE_ICONS: Readonly<Record<string, Icon>> = {
  awaiting: IconSignature,
  "open-pips": IconChartArrowsVertical,
  "violations-30-days": IconAlertOctagon,
  "policy-acknowledgement": IconScale,
};

/** Module row icons by module key (DashboardModuleKeys); unknown keys fall back to DEFAULT_MODULE_ICON. */
export const MODULE_ICONS: Readonly<Record<string, Icon>> = {
  scorecard: IconGauge,
  "performance-evaluation": IconReportAnalytics,
  coaching: IconMessageCircle,
  pip: IconTrendingUp,
  ovr: IconAlertOctagon,
  evr: IconCalendarCheck,
  policy: IconFileText,
};

export const DEFAULT_MODULE_ICON: Icon = IconFileText;

/** A signing action shows the signature mark; anything else shows its module's icon. */
export function isSignAction(item: RecentActivityDto): boolean {
  const action = item.action.toLowerCase();
  return action === "signed" || action === "acknowledged";
}

/** The red-tinted icon square used by module rows and Recent activity. */
export const ICON_TINT = "bg-primary/10 text-primary dark:bg-sidebar-primary/15 dark:text-sidebar-primary";
