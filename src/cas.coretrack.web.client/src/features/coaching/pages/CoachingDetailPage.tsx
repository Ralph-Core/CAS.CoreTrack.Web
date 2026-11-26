import { IconDownload, IconEdit, IconSignature } from "@tabler/icons-react";
import { Link } from "react-router-dom";
import { useAuth } from "@app/providers/AuthProvider";
import { Button } from "@shared/components/ui/button";
import { usePermission } from "@shared/hooks/usePermission";
import { useIsReadOnlyView } from "@shared/coretrack/lib/readOnlyView";
import { CoachingRecordLoader } from "@features/coaching/components/CoachingRecordLoader";
import { CoachingRecordShell } from "@features/coaching/components/CoachingRecordShell";
import { TemplateDownloadDialog } from "@features/coaching/components/TemplateDownloadDialog";
import { useTemplateDownload } from "@features/coaching/hooks/useCoachingDocuments";
import {
  COACHING_PERMISSIONS, canAcknowledge, canOfferEdit, coachingAcknowledgePath, coachingEditPath,
} from "@features/coaching/lib/coachingRules";
import type { CoachingDetailDto } from "@features/coaching/types";

/**
 * Coaching detail: the log as saved (coaching date, department, ticks with their "Others" text, the two rich
 * fields, supporting documents), its signatures, and the response once Completed. Download opens the template
 * dialog (ruling R12); Edit (while Pending, for those allowed) opens the edit page; the coached employee gets
 * Acknowledge Coaching. Writes are hidden during an Admin preview; the server refuses them anyway.
 */
export default function CoachingDetailPage() {
  return <CoachingRecordLoader>{(record) => <CoachingDetail record={record} />}</CoachingRecordLoader>;
}

function CoachingDetail({ record }: { record: CoachingDetailDto }) {
  const { user, accessTypes } = useAuth();
  const { has } = usePermission();
  const readOnly = useIsReadOnlyView();
  const download = useTemplateDownload();
  const me = user?.referenceId;
  // BR-CCH-004 / BR-SIG-002: while Pending, Admin/OM/BPM any log, the creator their own.
  const canEdit = !readOnly && has(COACHING_PERMISSIONS.edit) && canOfferEdit(record, { accessTypes, me });
  // BR-ACC-002: only the coached employee, while the log is unsigned.
  const canSign = !readOnly && has(COACHING_PERMISSIONS.acknowledge) && canAcknowledge(record, me);

  return (
    <>
      <CoachingRecordShell
        record={record}
        actions={
          <>
            <Button variant="outline" size="sm" onClick={() => download.open(record)}>
              <IconDownload aria-hidden />
              Download Coaching Document
            </Button>
            {canEdit ? (
              <Button asChild variant="outline" size="sm">
                <Link to={coachingEditPath(record.id)}><IconEdit aria-hidden />Edit</Link>
              </Button>
            ) : null}
          </>
        }
        signatureFooter={
          canSign ? (
            <Button asChild className="w-full">
              <Link to={coachingAcknowledgePath(record.id)}>
                <IconSignature aria-hidden />
                Acknowledge Coaching
              </Link>
            </Button>
          ) : null
        }
      />
      <TemplateDownloadDialog download={download} />
    </>
  );
}
