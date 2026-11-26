import { IconDownload, IconEye, IconMail, IconSignature, IconTrash } from "@tabler/icons-react";
import { useNavigate } from "react-router-dom";
import { toast } from "sonner";
import { useAuth } from "@app/providers/AuthProvider";
import type { RowAction } from "@shared/coretrack/components/RowActionsMenu";
import {
  EVALUATION_PERMISSIONS, canAcknowledge, canEmailAbout, canOfferDelete, emailActionLabel, evaluationAcknowledgePath,
  evaluationPath,
} from "@features/performanceEvaluations/lib/evaluationRules";
import { useEvaluationDocuments } from "@features/performanceEvaluations/hooks/useEvaluationDocuments";
import { evaluationQueries } from "@features/performanceEvaluations/queries";
import type { EvaluationListItemDto } from "@features/performanceEvaluations/types";

/**
 * The row menu (old Dashboard.jsx menu, status-aware): View Evaluation Detail, Download Evaluation
 * Record, then the email action ("Email to employee" while Pending, replacing the old "Send for
 * Acknowledgement"; "Resend signed PDF" once Completed), then Delete Evaluation Record last and red.
 * RowActionsMenu drops what the permission or the read-only view rules out: View and Download are the
 * only `readonly` actions, so HR view-only mode offers exactly those two (BR-PEV-011). `mine` adds
 * Acknowledge Evaluation for My records.
 */
export function useEvaluationRowActions({ mine = false }: { mine?: boolean } = {}) {
  const navigate = useNavigate();
  const { user, accessTypes } = useAuth();
  const documents = useEvaluationDocuments();
  const remove = evaluationQueries.useRemove();
  const me = user?.referenceId;

  return (row: EvaluationListItemDto): RowAction[] => [
    {
      id: "acknowledge", label: "Acknowledge Evaluation", icon: IconSignature,
      permission: EVALUATION_PERMISSIONS.acknowledge,
      when: mine && canAcknowledge(row, me), // BR-PEV-005: the subject, while unsigned
      onSelect: () => void navigate(evaluationAcknowledgePath(row.id)),
    },
    {
      id: "view", label: "View Evaluation Detail", icon: IconEye, readonly: true,
      onSelect: () => void navigate(evaluationPath(row.id)),
    },
    {
      id: "download", label: "Download Evaluation Record", icon: IconDownload, readonly: true,
      onSelect: () => documents.download(row),
    },
    {
      id: "email", label: emailActionLabel(row.status), icon: IconMail,
      permission: EVALUATION_PERMISSIONS.email, statuses: ["Pending", "Completed"],
      // The server checks the sender as the supervisor signer: the evaluation's own subject gets 409.
      when: !mine && canEmailAbout(row, me),
      onSelect: () => documents.email(row),
    },
    {
      id: "delete", label: "Delete Evaluation Record", icon: IconTrash, destructive: true,
      permission: EVALUATION_PERMISSIONS.delete,
      // BR-SIG-002: record admins any row; others their own, unsigned only; never one about yourself.
      when: !mine && canOfferDelete(row, { accessTypes, me }),
      confirm: {
        description: `The evaluation record for ${row.employeeName ?? "this employee"} will be removed and will no longer be available.`,
      },
      onSelect: async () => {
        try {
          await remove.mutateAsync(row.id);
          toast.success("Performance evaluation has been successfully deleted.");
        } catch (error) {
          documents.refetchOnConflict(error);
          throw error; // RowActionsMenu toasts the server's message
        }
      },
    },
  ];
}
