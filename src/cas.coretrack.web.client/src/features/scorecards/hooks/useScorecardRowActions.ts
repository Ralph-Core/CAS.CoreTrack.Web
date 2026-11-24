import { IconDownload, IconEye, IconMail, IconSignature, IconTrash } from "@tabler/icons-react";
import { useNavigate } from "react-router-dom";
import { toast } from "sonner";
import { useAuth } from "@app/providers/AuthProvider";
import type { RowAction } from "@shared/coretrack/components/RowActionsMenu";
import {
  SCORECARD_PERMISSIONS, canAcknowledge, canOfferDelete, emailActionLabel, scorecardAcknowledgePath, scorecardPath,
} from "@features/scorecards/lib/scorecardRules";
import { useScorecardDocuments } from "@features/scorecards/hooks/useScorecardDocuments";
import { scorecardQueries } from "@features/scorecards/queries";
import type { ScorecardListItemDto } from "@features/scorecards/types";

/**
 * The row menu (old Dashboard.jsx menu, status-aware): View Scorecard Detail, Download Scorecard,
 * then the email action ("Email to employee" while Pending, "Resend signed PDF" once Completed),
 * then Delete Scorecard Record last and red. RowActionsMenu drops what the permission or the
 * read-only view (HR, Admin preview) rules out; `mine` adds Acknowledge for My records.
 */
export function useScorecardRowActions({ mine = false }: { mine?: boolean } = {}) {
  const navigate = useNavigate();
  const { user, accessTypes } = useAuth();
  const documents = useScorecardDocuments();
  const remove = scorecardQueries.useRemove();
  const me = user?.referenceId;

  return (row: ScorecardListItemDto): RowAction[] => [
    {
      id: "acknowledge", label: "Acknowledge Scorecard", icon: IconSignature,
      permission: SCORECARD_PERMISSIONS.acknowledge,
      when: mine && canAcknowledge(row, me), // BR-SCR-004: the subject, while unsigned
      onSelect: () => void navigate(scorecardAcknowledgePath(row.id)),
    },
    {
      id: "view", label: "View Scorecard Detail", icon: IconEye, readonly: true,
      onSelect: () => void navigate(scorecardPath(row.id)),
    },
    {
      id: "download", label: "Download Scorecard", icon: IconDownload, readonly: true,
      onSelect: () => documents.download(row),
    },
    {
      id: "email", label: emailActionLabel(row.status), icon: IconMail,
      permission: SCORECARD_PERMISSIONS.email, statuses: ["Pending", "Completed"], when: !mine,
      onSelect: () => documents.email(row),
    },
    {
      id: "delete", label: "Delete Scorecard Record", icon: IconTrash, destructive: true,
      permission: SCORECARD_PERMISSIONS.delete,
      // BR-SIG-002: record admins any row; others their own, unsigned only.
      when: !mine && canOfferDelete(row, { accessTypes, me }),
      confirm: {
        description: `The scorecard record for ${row.employeeName ?? "this employee"} will be removed and will no longer be available.`,
      },
      onSelect: async () => {
        try {
          await remove.mutateAsync(row.id);
          toast.success("Scorecard has been successfully deleted.");
        } catch (error) {
          documents.refetchOnConflict(error);
          throw error; // RowActionsMenu toasts the server's message
        }
      },
    },
  ];
}
