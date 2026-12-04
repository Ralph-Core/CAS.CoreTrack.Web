import { useId } from "react";
import { IconSignature } from "@tabler/icons-react";
import { Button } from "@shared/components/ui/button";
import { cn } from "@shared/lib/cn";
import { StatusBadge } from "@shared/coretrack/components/StatusBadge";
import { formatDateTime } from "@shared/coretrack/lib/recordView";
import { useIsReadOnlyView } from "@shared/coretrack/lib/readOnlyView";
import type { PolicySignerDto } from "@features/policies/types";

interface ManagementSignaturesPanelProps {
  signers: readonly PolicySignerDto[];
  onSign: (signer: PolicySignerDto) => void;
  className?: string;
}

/**
 * Management Signatures (old ManagementSignaturePanel.jsx; BR-POL-006): each required role in display order with
 * Signed / Not signed, the signer and the date, and Sign or Re-sign by the server's `canSign` (hidden in a read-only
 * view). A re-sign keeps the earlier signature on record. Neither is needed before employees acknowledge.
 */
export function ManagementSignaturesPanel({ signers, onSign, className }: ManagementSignaturesPanelProps) {
  const titleId = useId();
  const readOnly = useIsReadOnlyView();
  return (
    <aside aria-labelledby={titleId} className={cn("space-y-4 rounded-xl bg-card p-4 text-card-foreground ring-1 ring-foreground/10", className)}>
      <div className="space-y-1">
        <h2 id={titleId} className="text-base font-semibold">Management Signatures</h2>
        <p className="text-sm text-muted-foreground">Sign off on this document on behalf of management.</p>
      </div>
      {signers.length === 0 ? (
        <p className="text-sm text-muted-foreground">This document has no required signers.</p>
      ) : (
        <ul className="grid gap-3 sm:grid-cols-2 2xl:grid-cols-1">
          {signers.map((signer) => (
            <li key={signer.managementRoleId} className="space-y-2 rounded-lg border border-border p-3">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <span className="text-sm font-medium">{signer.roleLabel}</span>
                <StatusBadge status={signer.signed ? "Signed" : "Not signed"} tone={signer.signed ? "success" : "warning"} />
              </div>
              {signer.signed ? (
                <p className="text-xs text-muted-foreground">
                  {signer.signerName ? <span className="font-medium text-foreground">{signer.signerName}</span> : null}
                  {signer.signerName && signer.signedAt ? " · " : null}
                  {signer.signedAt ? <time dateTime={signer.signedAt}>{formatDateTime(signer.signedAt)}</time> : null}
                </p>
              ) : null}
              {!readOnly && signer.canSign ? (
                <Button type="button" size="sm" variant={signer.signed ? "outline" : "default"} className="w-full" onClick={() => onSign(signer)}>
                  <IconSignature aria-hidden />{signer.signed ? "Re-sign" : "Sign"}
                  <span className="sr-only"> as {signer.roleLabel}</span>
                </Button>
              ) : null}
            </li>
          ))}
        </ul>
      )}
    </aside>
  );
}
