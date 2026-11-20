/**
 * Status colours shared by StatusBadge and the Signatures timeline. Pure.
 *
 * Pending = amber ("warning") and Completed = green ("success") follow the Ops Portal's
 * status chips. Amber, green and blue come from Tailwind's palette (no hex), chosen in
 * pairs that clear WCAG AA in light and dark; red stays for "danger" only.
 */

export const STATUS_TONES = ["neutral", "warning", "success", "info", "danger"] as const;
export type StatusTone = (typeof STATUS_TONES)[number];

export const STATUS_TONE_CLASSES: Record<StatusTone, string> = {
  neutral: "border-border bg-muted text-muted-foreground",
  warning:
    "border-amber-300 bg-amber-50 text-amber-900 dark:border-amber-800 dark:bg-amber-950 dark:text-amber-100",
  success:
    "border-emerald-300 bg-emerald-50 text-emerald-900 dark:border-emerald-800 dark:bg-emerald-950 dark:text-emerald-100",
  info: "border-blue-300 bg-blue-50 text-blue-900 dark:border-blue-800 dark:bg-blue-950 dark:text-blue-100",
  danger: "border-destructive/30 bg-destructive/10 text-destructive dark:bg-destructive/20",
};

/** Dot colour for the same tones (timeline markers). */
export const STATUS_DOT_CLASSES: Record<StatusTone, string> = {
  neutral: "bg-muted-foreground/40",
  warning: "bg-amber-500",
  success: "bg-emerald-600",
  info: "bg-blue-600",
  danger: "bg-destructive",
};

const KNOWN_TONES: Record<string, StatusTone> = {
  pending: "warning",
  completed: "success",
};

/**
 * The default tone for a status string (case-insensitive). Unknown statuses are neutral;
 * modules map their own (e.g. EVR) with StatusBadge's `tone` prop.
 *
 * @example
 * statusTone("Pending")   // → "warning"
 * statusTone("completed") // → "success"
 * statusTone("Draft")     // → "neutral"
 */
export function statusTone(status: string): StatusTone {
  return KNOWN_TONES[status.trim().toLowerCase()] ?? "neutral";
}
