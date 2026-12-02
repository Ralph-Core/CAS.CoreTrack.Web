import { useState } from "react";
import { IconDownload, IconEdit, IconSignature, IconTrash } from "@tabler/icons-react";
import { Link } from "react-router-dom";
import { Button } from "@shared/components/ui/button";
import { ConfirmDialog } from "@shared/components/common/ConfirmDialog";
import { SignatureDialog } from "@shared/coretrack/components/SignatureDialog";
import { useIsReadOnlyView } from "@shared/coretrack/lib/readOnlyView";
import { OvrRecordLoader } from "@features/violationReports/components/OvrRecordLoader";
import { OvrRecordShell } from "@features/violationReports/components/OvrRecordShell";
import { useOvrDelete, useOvrPdf, useOvrSupervisorSign } from "@features/violationReports/hooks/useOvrDocuments";
import { ovrAcknowledgePath, ovrEditPath } from "@features/violationReports/lib/ovrRules";
import type { OvrDetailDto } from "@features/violationReports/types";

/**
 * OVR detail: the report as saved, both signatures and the status. Every action follows the server's flags for this
 * viewer and is hidden in a read-only view: Edit until the employee signs (BR-SIG-002), Delete per the role table
 * with confirmation (BR-OVR-007, BR-SIG-004), Sign as Supervisor while Pending with no Supervisor signature, before
 * or after the employee (BR-OVR-004), and Review and Sign for the report's employee.
 */
export default function OvrDetailPage() {
  return <OvrRecordLoader>{(record) => <OvrDetail record={record} />}</OvrRecordLoader>;
}

function OvrDetail({ record }: { record: OvrDetailDto }) {
  const readOnly = useIsReadOnlyView();
  const pdf = useOvrPdf();
  const remove = useOvrDelete();
  const supervisorSign = useOvrSupervisorSign(record.id);
  const [signing, setSigning] = useState(false);

  return (
    <>
      <OvrRecordShell
        record={record}
        actions={
          <>
            <Button variant="outline" size="sm" onClick={() => void pdf(record)}><IconDownload aria-hidden />Download PDF</Button>
            {!readOnly && record.canEdit ? (
              <Button asChild variant="outline" size="sm"><Link to={ovrEditPath(record.id)}><IconEdit aria-hidden />Edit</Link></Button>
            ) : null}
            {!readOnly && record.canDelete ? (
              <Button variant="outline" size="sm" className="text-destructive" onClick={remove.askToDelete}>
                <IconTrash aria-hidden />Delete
              </Button>
            ) : null}
          </>
        }
        signatureFooter={
          readOnly || !(record.canSupervisorSign || record.canAcknowledge) ? null : (
            <div className="space-y-2">
              {record.canSupervisorSign ? (
                <Button className="w-full" onClick={() => setSigning(true)}><IconSignature aria-hidden />Sign as Supervisor</Button>
              ) : null}
              {record.canAcknowledge ? (
                <Button asChild className="w-full">
                  <Link to={ovrAcknowledgePath(record.id)}><IconSignature aria-hidden />Review and Sign</Link>
                </Button>
              ) : null}
            </div>
          )
        }
      />
      <SignatureDialog
        open={signing}
        onOpenChange={setSigning}
        title="Sign as Supervisor"
        description="Your signature is added to this violation report as the Supervisor. The report is completed once the employee has signed too."
        confirmLabel="Sign Report"
        onSign={supervisorSign}
      />
      <ConfirmDialog
        open={remove.confirming}
        title="Delete Violation Report?"
        description={`The violation report for ${record.employeeName ?? "this employee"} will be removed and will no longer be available.`}
        confirmLabel="Yes, Delete it!"
        isPending={remove.isDeleting}
        onConfirm={() => void remove.deleteFromDetail(record)}
        onCancel={remove.cancelDelete}
      />
    </>
  );
}
