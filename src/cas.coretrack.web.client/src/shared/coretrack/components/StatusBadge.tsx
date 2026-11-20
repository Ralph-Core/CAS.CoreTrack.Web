import { Badge } from "@shared/components/ui/badge";
import { cn } from "@shared/lib/cn";
import { STATUS_TONE_CLASSES, statusTone, type StatusTone } from "@shared/coretrack/lib/status";

export interface StatusBadgeProps {
  /** The status as stored, e.g. "Pending" or "Completed"; shown as-is. */
  status: string;
  /** Override the colour for module-specific statuses (e.g. EVR "Issued"). */
  tone?: StatusTone;
  className?: string;
}

/**
 * Record status pill. Pending is amber (waiting on a signature), Completed green
 * (signed and locked), as in the Ops Portal. Text always carries the meaning; colour
 * only repeats it.
 */
export function StatusBadge({ status, tone, className }: StatusBadgeProps) {
  const resolved = tone ?? statusTone(status);
  return (
    <Badge
      variant="outline"
      data-tone={resolved}
      className={cn("rounded-full", STATUS_TONE_CLASSES[resolved], className)}
    >
      {status}
    </Badge>
  );
}
