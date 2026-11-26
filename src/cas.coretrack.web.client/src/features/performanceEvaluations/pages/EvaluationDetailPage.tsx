import type { ReactNode } from "react";
import { IconDownload, IconMail, IconSignature } from "@tabler/icons-react";
import { Link } from "react-router-dom";
import { useAuth } from "@app/providers/AuthProvider";
import { Button } from "@shared/components/ui/button";
import { usePermission } from "@shared/hooks/usePermission";
import { useIsReadOnlyView } from "@shared/coretrack/lib/readOnlyView";
import { EvaluationRecordLoader } from "@features/performanceEvaluations/components/EvaluationRecordLoader";
import { EvaluationRecordShell } from "@features/performanceEvaluations/components/EvaluationRecordShell";
import { UpdateBar } from "@features/performanceEvaluations/components/UpdateBar";
import { useEvaluationDocuments } from "@features/performanceEvaluations/hooks/useEvaluationDocuments";
import { useEvaluationEditForm, type EvaluationEdit } from "@features/performanceEvaluations/hooks/useEvaluationEditForm";
import {
  EVALUATION_PERMISSIONS, canAcknowledge, canEmailAbout, canOfferEdit, emailActionLabel, evaluationAcknowledgePath,
} from "@features/performanceEvaluations/lib/evaluationRules";
import type { EvaluationDetailDto } from "@features/performanceEvaluations/types";

/**
 * Performance Evaluation detail: the stored evaluation (saved weights, overall and label, BR-PEV-008),
 * its Summary Report snapshot with the SFR3 cards its frozen flags allow, and signatures. Editable until
 * the employee acknowledges it (BR-SIG-002), with the "Update Scorecard" bar while changed. Read-only in
 * HR view-only mode and during an Admin preview.
 */
export default function EvaluationDetailPage() {
  return <EvaluationRecordLoader>{(record) => <EvaluationDetail record={record} />}</EvaluationRecordLoader>;
}

function EvaluationDetail({ record }: { record: EvaluationDetailDto }) {
  const { user, accessTypes } = useAuth();
  const { has } = usePermission();
  const readOnly = useIsReadOnlyView();
  const me = user?.referenceId;
  const editable = !readOnly && has(EVALUATION_PERMISSIONS.edit) && canOfferEdit(record, { accessTypes, me });
  // Keyed by id: a different evaluation starts a fresh form.
  return editable ? <EditableEvaluation key={record.id} record={record} /> : <EvaluationView record={record} />;
}

function EditableEvaluation({ record }: { record: EvaluationDetailDto }) {
  const edit = useEvaluationEditForm(record);
  return (
    <EvaluationView record={record} edit={edit}>
      <UpdateBar edit={edit} />
    </EvaluationView>
  );
}

function EvaluationView({ record, edit, children }: { record: EvaluationDetailDto; edit?: EvaluationEdit; children?: ReactNode }) {
  const { user } = useAuth();
  const { has } = usePermission();
  const readOnly = useIsReadOnlyView();
  const documents = useEvaluationDocuments();
  // Writes are hidden in HR view-only and during an Admin preview; the server refuses them anyway.
  const canEmail = !readOnly && has(EVALUATION_PERMISSIONS.email) && canEmailAbout(record, user?.referenceId);
  // BR-PEV-005: only the employee the evaluation is about, while it is unsigned.
  const canSign = !readOnly && has(EVALUATION_PERMISSIONS.acknowledge) && canAcknowledge(record, user?.referenceId);

  return (
    <EvaluationRecordShell
      record={record}
      includeSfr3
      edit={edit}
      actions={
        <>
          <Button variant="outline" size="sm" onClick={() => void documents.download(record)}>
            <IconDownload aria-hidden />
            Download Evaluation Record
          </Button>
          {canEmail ? (
            <Button variant="outline" size="sm" onClick={() => void documents.email(record)} disabled={documents.isEmailing}>
              <IconMail aria-hidden />
              {documents.isEmailing ? "Sending..." : emailActionLabel(record.status)}
            </Button>
          ) : null}
        </>
      }
      signatureFooter={
        canSign ? (
          <Button asChild className="w-full">
            <Link to={evaluationAcknowledgePath(record.id)}>
              <IconSignature aria-hidden />
              Acknowledge Evaluation
            </Link>
          </Button>
        ) : null
      }
    >
      {children}
    </EvaluationRecordShell>
  );
}
