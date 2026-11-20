import type { ReactNode } from "react";
import { Avatar, AvatarFallback, AvatarImage } from "@shared/components/ui/avatar";
import { FactsStrip, type RecordFact } from "@shared/coretrack/components/FactsStrip";
import { LockBanner } from "@shared/coretrack/components/LockBanner";
import { SignaturesPanel, type SignaturesPanelProps } from "@shared/coretrack/components/SignaturesPanel";
import { StatusBadge } from "@shared/coretrack/components/StatusBadge";
import { initials } from "@shared/coretrack/lib/recordView";
import { cn } from "@shared/lib/cn";

export interface RecordPageShellProps {
  /** The person the record is about; the page's heading. */
  person: { name: string; subtitle?: ReactNode; avatarUrl?: string | null };
  /** Small line above the name, e.g. "Scorecard #31". */
  recordLabel?: string;
  /** Record status, e.g. "Pending" | "Completed"; shown as a StatusBadge. */
  status?: string;
  /** Header buttons, e.g. Download, Edit. The page decides which apply. */
  actions?: ReactNode;
  facts?: readonly RecordFact[];
  /** Shows the lock banner above the content. The page passes the server's flag (BR-SIG-002). */
  locked?: boolean;
  /** Replaces the default lock banner text. */
  lockMessage?: ReactNode;
  /** Bar above everything, e.g. an "Update Scorecard" bar or a "Not available" notice. */
  notice?: ReactNode;
  /** The Signatures side panel. Omit for pages without signatures. */
  signatures?: SignaturesPanelProps;
  /** Content panels. */
  children: ReactNode;
}

/**
 * Record page layout: avatar header with status and actions, facts strip, lock banner,
 * content, and the Signatures side panel (beside the content from `lg`, below it under).
 */
export function RecordPageShell({
  person, recordLabel, status, actions, facts = [], locked = false, lockMessage, notice,
  signatures, children,
}: RecordPageShellProps) {
  return (
    <div className="space-y-4">
      {notice}
      <header className="space-y-4 rounded-xl bg-card p-4 text-card-foreground ring-1 ring-foreground/10 sm:p-5">
        <div className="flex flex-wrap items-start gap-4">
          <Avatar size="lg" className="size-12">
            {person.avatarUrl ? <AvatarImage src={person.avatarUrl} alt="" /> : null}
            <AvatarFallback className="font-medium">{initials(person.name)}</AvatarFallback>
          </Avatar>
          <div className="min-w-0 flex-1 space-y-0.5">
            {recordLabel ? <p className="text-xs font-medium text-muted-foreground">{recordLabel}</p> : null}
            <div className="flex flex-wrap items-center gap-2">
              <h1 className="text-xl font-semibold tracking-tight">{person.name}</h1>
              {status ? <StatusBadge status={status} /> : null}
            </div>
            {person.subtitle ? <div className="text-sm text-muted-foreground">{person.subtitle}</div> : null}
          </div>
          {actions ? <div className="flex flex-wrap items-center gap-2">{actions}</div> : null}
        </div>
        <FactsStrip facts={facts} />
      </header>

      {locked ? <LockBanner>{lockMessage}</LockBanner> : null}

      <div
        className={
          signatures
            ? "grid items-start gap-4 lg:grid-cols-[minmax(0,1fr)_20rem]"
            : "grid gap-4"
        }
      >
        <div className="min-w-0 space-y-4">{children}</div>
        {signatures ? (
          <SignaturesPanel {...signatures} className={cn("lg:sticky lg:top-4", signatures.className)} />
        ) : null}
      </div>
    </div>
  );
}
