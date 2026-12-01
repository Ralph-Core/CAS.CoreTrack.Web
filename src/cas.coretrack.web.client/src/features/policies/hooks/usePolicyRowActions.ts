import { IconDownload, IconEye, IconListDetails, IconTrash } from "@tabler/icons-react";
import { useNavigate } from "react-router-dom";
import type { RowAction } from "@shared/coretrack/components/RowActionsMenu";
import { usePolicyDelete, usePolicyDownload, type PolicyFileTarget } from "@features/policies/hooks/usePolicyDocuments";
import { POLICY_PERMISSIONS, deleteWording, policySummaryPath } from "@features/policies/lib/policyRules";
import type { PolicyListItemDto } from "@features/policies/types";

/**
 * The dashboard row menu (prototype; old PolicyTable.jsx / PolicyCards.jsx): Preview Document, View Document Summary,
 * Download Document, then Delete Document Policy last and red, by the row's `canDelete`, with confirmation
 * (BR-SIG-004, ruling R8). The cards and the table use the same list. Download saves the document as the preview
 * shows it (GET /{id}/preview); an employee's signed copy is downloaded from the summary.
 */
export function usePolicyRowActions(onPreview: (target: PolicyFileTarget) => void) {
  const navigate = useNavigate();
  const download = usePolicyDownload();
  const remove = usePolicyDelete();

  return (row: PolicyListItemDto): RowAction[] => {
    const target: PolicyFileTarget = { id: row.id, documentName: row.documentName };
    return [
      { id: "preview", label: "Preview Document", icon: IconEye, readonly: true, onSelect: () => onPreview(target) },
      {
        id: "summary", label: "View Document Summary", icon: IconListDetails, readonly: true,
        onSelect: () => void navigate(policySummaryPath(row.id)),
      },
      { id: "download", label: "Download Document", icon: IconDownload, readonly: true, onSelect: () => download(target) },
      {
        id: "delete", label: "Delete Document Policy", icon: IconTrash, destructive: true,
        permission: POLICY_PERMISSIONS.delete,
        when: row.canDelete, // ruling R8: Admin/OM/BPM any, DL within their reach (the server's flag)
        confirm: deleteWording(row.documentName),
        onSelect: () => remove.deleteFromRow(row.id),
      },
    ];
  };
}
