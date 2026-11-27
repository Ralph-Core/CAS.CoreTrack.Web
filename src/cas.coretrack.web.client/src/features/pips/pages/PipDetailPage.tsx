import { IconDownload, IconEdit, IconSignature, IconTrash } from "@tabler/icons-react";
import { Link } from "react-router-dom";
import { Button } from "@shared/components/ui/button";
import { ConfirmDialog } from "@shared/components/common/ConfirmDialog";
import { useIsReadOnlyView } from "@shared/coretrack/lib/readOnlyView";
import { CheckInDialog } from "@features/pips/components/CheckInDialog";
import { CheckInLogs } from "@features/pips/components/CheckInLogs";
import { PipRecordLoader } from "@features/pips/components/PipRecordLoader";
import { PipRecordShell } from "@features/pips/components/PipRecordShell";
import { useCheckInDialog } from "@features/pips/hooks/useCheckInDialog";
import { usePipDelete, usePipPdf } from "@features/pips/hooks/usePipDocuments";
import { pipAcknowledgePath, pipEditPath } from "@features/pips/lib/pipRules";
import type { PipDetailDto } from "@features/pips/types";

/**
 * PIP detail (old View Detail): the PIP as saved, its signatures, and the Weekly Check-in Logs with Add / Edit /
 * Delete. Every write follows the server's flags for this viewer (`canEdit`, `canDelete`, `canAddCheckIn`, and
 * each check-in's own), and is hidden during an Admin preview; the server refuses them anyway. The employee the
 * PIP is about is sent to the acknowledgement page to sign.
 */
export default function PipDetailPage() {
  return <PipRecordLoader>{(record) => <PipDetail record={record} />}</PipRecordLoader>;
}

function PipDetail({ record }: { record: PipDetailDto }) {
  const readOnly = useIsReadOnlyView();
  const dialog = useCheckInDialog();
  const pdf = usePipPdf();
  const remove = usePipDelete();
  const toSign = record.canAcknowledge || record.checkIns.some((c) => c.canAcknowledge);

  return (
    <>
      <PipRecordShell
        record={record}
        actions={
          <>
            <Button variant="outline" size="sm" onClick={() => void pdf(record)}><IconDownload aria-hidden />Download PDF</Button>
            {!readOnly && record.canEdit ? (
              <Button asChild variant="outline" size="sm"><Link to={pipEditPath(record.id)}><IconEdit aria-hidden />Edit</Link></Button>
            ) : null}
            {!readOnly && record.canDelete ? (
              <Button variant="outline" size="sm" className="text-destructive" onClick={remove.askToDelete}>
                <IconTrash aria-hidden />Delete
              </Button>
            ) : null}
          </>
        }
        signatureFooter={
          !readOnly && toSign ? (
            <Button asChild className="w-full">
              <Link to={pipAcknowledgePath(record.id)}><IconSignature aria-hidden />Review and Sign</Link>
            </Button>
          ) : null
        }
      >
        <CheckInLogs record={record} mode="manage" dialog={dialog} />
      </PipRecordShell>
      <CheckInDialog dialog={dialog} />
      <ConfirmDialog
        open={remove.confirming}
        title="Delete PIP Record?"
        description={`The PIP record for ${record.employeeName ?? "this employee"} will be removed and will no longer be available.`}
        confirmLabel="Yes, Delete it!"
        isPending={remove.isDeleting}
        onConfirm={() => void remove.deleteFromDetail(record)}
        onCancel={remove.cancelDelete}
      />
    </>
  );
}
