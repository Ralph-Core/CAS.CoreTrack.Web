import { useId, type ReactNode } from "react";
import { cn } from "@shared/lib/cn";
import { StatusBadge } from "@shared/coretrack/components/StatusBadge";
import { STATUS_DOT_CLASSES } from "@shared/coretrack/lib/status";
import {
  formatDateTime, isPngDataUrl, isSigned, signatureTimeline, type SignatureEntry, type TimelineEvent,
} from "@shared/coretrack/lib/recordView";

export interface SignaturesPanelProps {
  /** Slots in the module's signing order. Roles are never assumed here. */
  signatures: readonly SignatureEntry[];
  /** Record status shown in the header, e.g. "Pending". */
  status?: string;
  /** Timeline steps; defaults to one step per signature slot (plus `created`). */
  timeline?: readonly TimelineEvent[];
  /** Adds a "Record created" first step to the default timeline. */
  created?: { at?: string | null; by?: string | null };
  /** Slot for the page's own sign control (e.g. "Sign Here" for the current user). */
  footer?: ReactNode;
  className?: string;
}

/** The record page's side panel: each signature, then the status timeline. */
export function SignaturesPanel({
  signatures, status, timeline, created, footer, className,
}: SignaturesPanelProps) {
  const titleId = useId();
  const steps = timeline ?? signatureTimeline(signatures, created);
  return (
    <aside
      aria-labelledby={titleId}
      className={cn("space-y-5 rounded-xl bg-card p-4 text-card-foreground ring-1 ring-foreground/10", className)}
    >
      <div className="flex items-center justify-between gap-2">
        <h2 id={titleId} className="text-base font-semibold">Signatures</h2>
        {status ? <StatusBadge status={status} /> : null}
      </div>

      <ul className="space-y-3">
        {signatures.map((s) => (
          <li key={s.role} className="space-y-1.5">
            <p className="text-xs font-medium text-muted-foreground">{s.label}</p>
            <div className="flex h-20 items-center justify-center rounded-lg border border-dashed border-border bg-background">
              {isPngDataUrl(s.imageDataUrl) ? (
                <img
                  src={s.imageDataUrl}
                  alt={`${s.label}${s.signerName ? ` of ${s.signerName}` : ""}`}
                  className="max-h-full max-w-full object-contain dark:invert"
                />
              ) : (
                <span className="text-sm text-muted-foreground">
                  {isSigned(s) ? "Signed" : "Not signed yet"}
                </span>
              )}
            </div>
            {s.signerName || s.signedAt ? (
              <p className="text-xs text-muted-foreground">
                {s.signerName ? <span className="font-medium text-foreground">{s.signerName}</span> : null}
                {s.signerName && s.signedAt ? " · " : null}
                {s.signedAt ? <time dateTime={s.signedAt}>{formatDateTime(s.signedAt)}</time> : null}
              </p>
            ) : null}
          </li>
        ))}
      </ul>

      {steps.length > 0 ? (
        <div className="space-y-2">
          <h3 className="text-sm font-semibold">Status timeline</h3>
          <ol className="relative space-y-3 border-l border-border pl-4">
            {steps.map((step) => (
              <li key={step.key} className="relative">
                <span
                  aria-hidden
                  className={cn(
                    "absolute top-1.5 -left-[21px] size-2.5 rounded-full ring-2 ring-card",
                    STATUS_DOT_CLASSES[step.done ? "success" : "neutral"],
                  )}
                />
                <p className={cn("text-sm", step.done ? "font-medium" : "text-muted-foreground")}>
                  {step.label}
                  <span className="sr-only">{step.done ? " (done)" : " (waiting)"}</span>
                </p>
                {step.by || step.at ? (
                  <p className="text-xs text-muted-foreground">
                    {step.by}
                    {step.by && step.at ? " · " : null}
                    {step.at ? <time dateTime={step.at}>{formatDateTime(step.at)}</time> : null}
                  </p>
                ) : null}
              </li>
            ))}
          </ol>
        </div>
      ) : null}

      {footer}
    </aside>
  );
}
