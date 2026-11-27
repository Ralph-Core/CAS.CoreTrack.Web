import { useState } from "react";
import { IconInfoCircle, IconSignature } from "@tabler/icons-react";
import { Button } from "@shared/components/ui/button";
import { SignatureDialog } from "@shared/coretrack/components/SignatureDialog";
import { useIsReadOnlyView } from "@shared/coretrack/lib/readOnlyView";
import { CheckInLogs } from "@features/pips/components/CheckInLogs";
import { PipRecordLoader } from "@features/pips/components/PipRecordLoader";
import { PipRecordShell } from "@features/pips/components/PipRecordShell";
import { usePipSigning } from "@features/pips/hooks/usePipSigning";
import { signingNotice } from "@features/pips/lib/recordView";
import type { PipDetailDto } from "@features/pips/types";

/**
 * Employee acknowledgement (old EmployeeAcknowledgement.jsx): the PIP read-only, "Sign PIP" for the PIP itself
 * and "Sign Check-in" on each check-in, each with the version on screen (signature only, no comment). The buttons
 * follow the server's flags (only the employee the PIP is about, each once); the page stays open after a signature,
 * since check-ins may still wait.
 */
export default function PipAcknowledgePage() {
  return <PipRecordLoader>{(record) => <PipAcknowledge record={record} />}</PipRecordLoader>;
}

function PipAcknowledge({ record }: { record: PipDetailDto }) {
  const readOnly = useIsReadOnlyView();
  const { signPip } = usePipSigning(record);
  const [signing, setSigning] = useState(false);
  const notice = signingNotice(record, readOnly);

  return (
    <>
      <PipRecordShell
        record={record}
        notice={
          <p role="status" className="flex items-start gap-2 rounded-lg border border-border bg-muted px-4 py-3 text-sm">
            <IconInfoCircle aria-hidden className="mt-0.5 size-4 shrink-0 text-muted-foreground" />
            {notice}
          </p>
        }
        signatureFooter={
          !readOnly && record.canAcknowledge ? (
            <Button className="w-full" onClick={() => setSigning(true)}><IconSignature aria-hidden />Sign PIP</Button>
          ) : null
        }
      >
        <CheckInLogs record={record} mode="sign" />
      </PipRecordShell>
      <SignatureDialog
        open={signing}
        onOpenChange={setSigning}
        title="Sign this PIP"
        description="Your signature acknowledges this Performance Improvement Plan. Once signed, it can no longer be edited."
        confirmLabel="Sign PIP"
        onSign={signPip}
      />
    </>
  );
}
