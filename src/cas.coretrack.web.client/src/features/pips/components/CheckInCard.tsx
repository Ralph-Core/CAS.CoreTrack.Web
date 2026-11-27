import type { ReactNode } from "react";
import { IconChevronDown, IconLock } from "@tabler/icons-react";
import { Collapsible, CollapsibleContent, CollapsibleTrigger } from "@shared/components/ui/collapsible";
import { StatusBadge } from "@shared/coretrack/components/StatusBadge";
import { formatDateTime, isPngDataUrl } from "@shared/coretrack/lib/recordView";
import { CommentBlock } from "@features/scorecards/components/RecordPanels";
import { longDate } from "@features/scorecards/lib/format";
import { checkInSignatures, dateRange } from "@features/pips/lib/recordView";
import type { PipCheckInDto } from "@features/pips/types";

interface CheckInCardProps {
  checkIn: PipCheckInDto;
  /** 1-based, oldest first. */
  number: number;
  employeeName?: string | null;
  /** The buttons that apply (Edit / Delete, or Sign), decided by the caller from the check-in's flags. */
  actions?: ReactNode;
}

/**
 * One weekly check-in (BR-PIP-003, BR-PIP-006): its dates, one note per objective under the name copied at save,
 * the Manager / Team Leader and employee signatures, and its state. Open while it waits for the employee's
 * signature; a signed one is locked (BR-PIP-005) and starts closed.
 */
export function CheckInCard({ checkIn, number, employeeName, actions }: CheckInCardProps) {
  const signed = checkIn.isSignedByEmployee;
  const facts = [
    { label: "Check-In Date", value: longDate(checkIn.checkInDate) },
    { label: "Evaluation Period", value: dateRange(checkIn.evaluationStart, checkIn.evaluationEnd) },
    { label: "Weekly Check-out Date", value: longDate(checkIn.weeklyCheckoutDate) },
    { label: "Manager / Team Leader", value: checkIn.managerName },
  ];

  return (
    <Collapsible defaultOpen={!signed} className="min-w-0 rounded-xl border border-border">
      <div className="flex flex-wrap items-center gap-2 p-3 sm:p-4">
        <CollapsibleTrigger className="group flex min-w-0 flex-1 items-center gap-2 rounded-md text-left focus-visible:ring-2 focus-visible:ring-ring focus-visible:outline-none">
          <IconChevronDown aria-hidden className="size-4 shrink-0 transition-transform group-data-[state=closed]:-rotate-90" />
          <span className="min-w-0">
            <span className="block text-sm font-semibold">Weekly Check-in #{number}</span>
            <span className="block text-xs text-muted-foreground">{longDate(checkIn.checkInDate)}</span>
          </span>
        </CollapsibleTrigger>
        <StatusBadge status={signed ? "Signed" : "Awaiting employee signature"} tone={signed ? "success" : "warning"} />
        {actions ? <div className="flex flex-wrap gap-2">{actions}</div> : null}
      </div>
      <CollapsibleContent className="min-w-0 space-y-4 border-t border-border p-3 sm:p-4">
        {signed ? (
          <p className="flex items-center gap-2 text-sm text-muted-foreground">
            <IconLock aria-hidden className="size-4 shrink-0 text-primary" />
            Signed by the employee. This check-in is locked.
          </p>
        ) : null}
        <dl className="grid gap-x-6 gap-y-3 sm:grid-cols-2">
          {facts.map((fact) => (
            <div key={fact.label} className="min-w-0">
              <dt className="text-sm text-muted-foreground">{fact.label}</dt>
              <dd className="mt-0.5 text-sm font-semibold break-words">{fact.value || "—"}</dd>
            </div>
          ))}
        </dl>
        {checkIn.notes.map((note) => (
          <CommentBlock key={note.objectiveId} label={note.objectiveName ?? `Objective ${note.objectiveId}`} text={note.notes} rich />
        ))}
        <ul className="grid gap-3 sm:grid-cols-2" aria-label={`Signatures of Weekly Check-in #${number}`}>
          {checkInSignatures(checkIn, employeeName).map((slot) => (
            <li key={slot.role} className="min-w-0 space-y-1.5">
              <p className="text-xs font-medium text-muted-foreground">{slot.label}</p>
              <div className="flex h-16 items-center justify-center rounded-lg border border-dashed border-border bg-background">
                {isPngDataUrl(slot.imageDataUrl) ? (
                  <img src={slot.imageDataUrl} alt={`${slot.label} signature${slot.signerName ? ` of ${slot.signerName}` : ""}`} className="max-h-full max-w-full object-contain dark:invert" />
                ) : (
                  <span className="text-sm text-muted-foreground">Not signed yet</span>
                )}
              </div>
              {slot.signerName || slot.signedAt ? (
                <p className="text-xs text-muted-foreground">
                  {slot.signerName ? <span className="font-medium text-foreground">{slot.signerName}</span> : null}
                  {slot.signerName && slot.signedAt ? " · " : null}
                  {slot.signedAt ? <time dateTime={slot.signedAt}>{formatDateTime(slot.signedAt)}</time> : null}
                </p>
              ) : null}
            </li>
          ))}
        </ul>
      </CollapsibleContent>
    </Collapsible>
  );
}
