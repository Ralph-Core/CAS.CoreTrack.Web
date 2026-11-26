import { IconDownload, IconEdit, IconEye, IconSignature, IconTrash } from "@tabler/icons-react";
import { useNavigate } from "react-router-dom";
import { toast } from "sonner";
import { useAuth } from "@app/providers/AuthProvider";
import type { RowAction } from "@shared/coretrack/components/RowActionsMenu";
import {
  COACHING_PERMISSIONS, canAcknowledge, canOfferDelete, canOfferEdit, coachingAcknowledgePath, coachingEditPath, coachingPath,
} from "@features/coaching/lib/coachingRules";
import { useCoachingDocuments, type CoachingDocumentTarget } from "@features/coaching/hooks/useCoachingDocuments";
import { coachingQueries } from "@features/coaching/queries";
import type { CoachingListItemDto } from "@features/coaching/types";

/**
 * The row menu (old dashboard menu, status-aware): View Coaching Detail, Edit Coaching Log (while Pending, for
 * those allowed), Download Coaching Document (opens the template dialog through `onDownload`), then Delete
 * Coaching Record last and red, with confirmation (BR-SIG-004). RowActionsMenu drops what the permission or the
 * read-only view rules out; `mine` adds Acknowledge for My records and leaves out edit and delete.
 */
export function useCoachingRowActions({
  mine = false, onDownload,
}: { mine?: boolean; onDownload: (target: CoachingDocumentTarget) => void }) {
  const navigate = useNavigate();
  const { user, accessTypes } = useAuth();
  const documents = useCoachingDocuments();
  const remove = coachingQueries.useRemove();
  const me = user?.referenceId;

  return (row: CoachingListItemDto): RowAction[] => [
    {
      id: "acknowledge", label: "Acknowledge Coaching", icon: IconSignature,
      permission: COACHING_PERMISSIONS.acknowledge,
      when: mine && canAcknowledge(row, me), // BR-ACC-002: the coached employee, while unsigned
      onSelect: () => void navigate(coachingAcknowledgePath(row.id)),
    },
    {
      id: "view", label: "View Coaching Detail", icon: IconEye, readonly: true,
      onSelect: () => void navigate(coachingPath(row.id)),
    },
    {
      id: "edit", label: "Edit Coaching Log", icon: IconEdit,
      permission: COACHING_PERMISSIONS.edit, statuses: ["Pending"],
      // BR-CCH-004 / BR-SIG-002: Admin/OM/BPM any, the creator their own, while Pending.
      when: !mine && canOfferEdit(row, { accessTypes, me }),
      onSelect: () => void navigate(coachingEditPath(row.id)),
    },
    {
      id: "download", label: "Download Coaching Document", icon: IconDownload, readonly: true,
      onSelect: () => onDownload(row),
    },
    {
      id: "delete", label: "Delete Coaching Record", icon: IconTrash, destructive: true,
      permission: COACHING_PERMISSIONS.delete,
      // BR-CCH-007: Admin/OM/BPM any log, even Completed; DL/STL/TL their own while Pending.
      when: !mine && canOfferDelete(row, { accessTypes, me }),
      confirm: {
        description: `The coaching record for ${row.employeeName ?? "this employee"} will be removed and will no longer be available.`,
      },
      onSelect: async () => {
        try {
          await remove.mutateAsync(row.id);
          toast.success("Coaching record deleted successfully.");
        } catch (error) {
          documents.refetchOnConflict(error);
          throw error; // RowActionsMenu toasts the server's message
        }
      },
    },
  ];
}
