import { useState } from "react";
import { IconSignature } from "@tabler/icons-react";
import { Button } from "@shared/components/ui/button";
import { SignatureDialog } from "@shared/coretrack/components/SignatureDialog";
import { Panel } from "@features/scorecards/components/RecordPanels";
import { useAcknowledgeSignature } from "@features/performanceEvaluations/hooks/useAcknowledgeSignature";

/**
 * "Your Acknowledgement" (prototype "Employee page": signature only, auto-submits). Sign Here opens the
 * shared signature dialog (Draw / Saved); confirming the signature submits the acknowledgement at once
 * (BR-PEV-005). There is no comments field.
 */
export function AcknowledgePanel({
  id, version, employeeName,
}: { id: number; version: string; employeeName?: string | null }) {
  const [open, setOpen] = useState(false);
  const { sign, isSigning } = useAcknowledgeSignature(id, version);

  return (
    <Panel title="Your Acknowledgement">
      <p className="text-sm text-muted-foreground">
        Read the evaluation above, then sign. Your signature acknowledges the evaluation and is submitted as soon as you
        confirm it.
      </p>
      <div className="space-y-1">
        <Button type="button" onClick={() => setOpen(true)} disabled={isSigning}>
          <IconSignature aria-hidden />
          {isSigning ? "Submitting..." : "Sign Here"}
        </Button>
        {employeeName ? (
          <div className="pt-2">
            <p className="text-base font-semibold">{employeeName}</p>
            <p className="text-sm text-muted-foreground">Conforme</p>
          </div>
        ) : null}
      </div>
      <SignatureDialog
        open={open}
        onOpenChange={setOpen}
        title="Employee Signature"
        description="Draw your signature, or choose one you saved before. Confirming it submits your acknowledgement."
        confirmLabel="Sign and submit"
        onSign={sign}
      />
    </Panel>
  );
}
