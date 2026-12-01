import { IconCircleCheck, IconClock } from "@tabler/icons-react";
import { Badge } from "@shared/components/ui/badge";
import { StatusBadge } from "@shared/coretrack/components/StatusBadge";
import { cn } from "@shared/lib/cn";
import { policyStatusTone } from "@features/policies/lib/policyRules";

/** The assignment level and its target names as badges (ruling R10). */
export function AssignmentBadges({ level, targets, className }: { level: string; targets: readonly string[]; className?: string }) {
  return (
    <div className={cn("flex min-w-0 flex-wrap items-center gap-1", className)}>
      <Badge variant="secondary" className="rounded-full">{level}</Badge>
      {targets.map((target) => (
        <Badge key={target} variant="outline" className="max-w-full truncate rounded-full" title={target}>{target}</Badge>
      ))}
    </div>
  );
}

/** Acknowledged (green) / Pending (amber); the word carries the meaning. */
export function PolicyStatusBadge({ status }: { status: string }) {
  return <StatusBadge status={status} tone={policyStatusTone(status)} />;
}

/** Whether every required management signer has signed (BR-POL-006). */
export function ManagementSignedTag({ signed }: { signed: boolean }) {
  return signed ? (
    <span className="inline-flex items-center gap-1 text-xs text-emerald-700 dark:text-emerald-400">
      <IconCircleCheck aria-hidden className="size-4" />Management signed
    </span>
  ) : (
    <span className="inline-flex items-center gap-1 text-xs text-muted-foreground">
      <IconClock aria-hidden className="size-4" />Management not signed
    </span>
  );
}

/** The acknowledgement progress bar (0–100), labelled for assistive tech. */
export function ProgressBar({ value, label }: { value: number; label: string }) {
  const clamped = Math.max(0, Math.min(100, value));
  return (
    <div role="progressbar" aria-label={label} aria-valuemin={0} aria-valuemax={100} aria-valuenow={clamped} className="h-2 w-full overflow-hidden rounded-full bg-muted">
      <div className="h-full rounded-full bg-emerald-600 transition-[width] dark:bg-emerald-500" style={{ width: `${clamped}%` }} />
    </div>
  );
}
