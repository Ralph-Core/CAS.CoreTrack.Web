import { IconCircleCheck, IconDownload, IconSignature } from "@tabler/icons-react";
import { useParams } from "react-router-dom";
import { Button } from "@shared/components/ui/button";
import { PageHeader } from "@shared/components/common/PageHeader";
import { SignatureDialog } from "@shared/coretrack/components/SignatureDialog";
import { formatDateTime } from "@shared/coretrack/lib/recordView";
import { useIsReadOnlyView } from "@shared/coretrack/lib/readOnlyView";
import { parseRecordId } from "@features/scorecards/lib/recordView";
import { PolicyFileView } from "@features/policies/components/PolicyFileView";
import { PolicyLoader } from "@features/policies/components/PolicyLoader";
import { usePolicyAcknowledge } from "@features/policies/hooks/usePolicyAcknowledge";
import { usePolicyDownload } from "@features/policies/hooks/usePolicyDocuments";
import { policyQueries, usePolicyFile } from "@features/policies/queries";
import type { PolicyDocumentHeaderDto } from "@features/policies/types";

/**
 * The employee page (old AcknowledgementDocument.jsx): the document name, the instruction, my copy rendered in the
 * app, and the full-width ACKNOWLEDGE AND SIGN while the server's `canAcknowledge` says I may (once, BR-POL-005);
 * afterwards the acknowledged date instead, and the preview shows my signature. Download saves the copy already
 * fetched for the viewer (a manager outside the audience has no copy of their own to download: 409).
 */
export default function PolicyDocumentPage() {
  const id = parseRecordId(useParams().id);
  const header = policyQueries.useDetail(id ?? undefined);
  return (
    <PolicyLoader id={id} query={header} what="the policy document">
      {(document) => <PolicyDocument document={document} />}
    </PolicyLoader>
  );
}

function PolicyDocument({ document }: { document: PolicyDocumentHeaderDto }) {
  const readOnly = useIsReadOnlyView();
  const file = usePolicyFile(document.documentId, undefined);
  const download = usePolicyDownload();
  const acknowledge = usePolicyAcknowledge(document.documentId);
  const target = { id: document.documentId, documentName: document.documentName, own: true };

  return (
    <div className="min-w-0 space-y-4">
      <PageHeader
        title={document.documentName}
        description="Please read the document and confirm your acknowledgment by signing."
        action={
          <Button variant="outline" size="sm" disabled={!file.data} onClick={() => void download(target, file.data)}>
            <IconDownload aria-hidden />Download
          </Button>
        }
      />

      <div aria-live="polite">
        {document.acknowledgedAt ? (
          <p className="flex items-center gap-2 rounded-lg border border-border bg-muted px-4 py-3 text-sm">
            <IconCircleCheck aria-hidden className="size-4 shrink-0 text-emerald-700 dark:text-emerald-400" />
            <span>
              <span className="font-semibold">Acknowledged</span>{" "}
              <span className="text-muted-foreground">on <time dateTime={document.acknowledgedAt}>{formatDateTime(document.acknowledgedAt)}</time>.</span>
            </span>
          </p>
        ) : null}
      </div>

      <PolicyFileView file={file} title={document.documentName} className="h-[70vh] min-h-96" />

      {!readOnly && document.canAcknowledge ? (
        <Button size="lg" className="w-full uppercase" onClick={() => acknowledge.setSigning(true)}>
          <IconSignature aria-hidden />Acknowledge and Sign
        </Button>
      ) : null}

      <SignatureDialog
        open={acknowledge.signing}
        onOpenChange={acknowledge.setSigning}
        title="Acknowledge and Sign"
        description="By providing an electronic signature, you agree it constitutes an effective original signature for all purposes under this document."
        confirmLabel="Acknowledge and Sign"
        onSign={acknowledge.sign}
      />
    </div>
  );
}
