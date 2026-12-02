import { IconDownload, IconEdit, IconEye, IconSignature, IconTrash } from "@tabler/icons-react";
import { useNavigate } from "react-router-dom";
import { useAuth } from "@app/providers/AuthProvider";
import type { RowAction } from "@shared/coretrack/components/RowActionsMenu";
import { useOvrDelete, useOvrPdf } from "@features/violationReports/hooks/useOvrDocuments";
import {
  OVR_PERMISSIONS, canOfferDelete, canOfferEdit, ovrAcknowledgePath, ovrEditPath, ovrPath, waitsForMySignature,
} from "@features/violationReports/lib/ovrRules";
import type { OvrListItemDto } from "@features/violationReports/types";

/**
 * The row menu: Review and Sign (My records), View Report, Edit Report (until the employee signs), Download
 * Report, then Delete Report last and red, with confirmation (BR-SIG-004). RowActionsMenu drops what the permission
 * or the read-only view rules out; the row rules follow the role table as far as a row can tell
 * (`lib/ovrRules.ts`); the server refuses the rest and the menu shows its message.
 */
export function useOvrRowActions({ mine = false }: { mine?: boolean } = {}) {
  const navigate = useNavigate();
  const { user, accessTypes } = useAuth();
  const pdf = useOvrPdf();
  const remove = useOvrDelete();
  const me = user?.referenceId;

  return (row: OvrListItemDto): RowAction[] => [
    {
      id: "sign", label: "Review and Sign", icon: IconSignature,
      permission: OVR_PERMISSIONS.acknowledge,
      when: mine && waitsForMySignature(row, me), // BR-OVR-004: only the report's employee, once
      onSelect: () => void navigate(ovrAcknowledgePath(row.id)),
    },
    {
      id: "view", label: "View Report", icon: IconEye, readonly: true,
      onSelect: () => void navigate(ovrPath(row.id)),
    },
    {
      id: "edit", label: "Edit Report", icon: IconEdit,
      permission: OVR_PERMISSIONS.edit,
      // BR-SIG-002: Admin/OM/BPM any, DL/STL/TL their own, until the employee signs.
      when: !mine && canOfferEdit(row, { accessTypes, me }),
      onSelect: () => void navigate(ovrEditPath(row.id)),
    },
    {
      id: "download", label: "Download Report", icon: IconDownload, readonly: true,
      onSelect: () => pdf(row),
    },
    {
      id: "delete", label: "Delete Report", icon: IconTrash, destructive: true,
      permission: OVR_PERMISSIONS.delete,
      // BR-OVR-007: Admin/OM/BPM any report, even signed; DL/STL/TL their own while the employee has not signed.
      when: !mine && canOfferDelete(row, { accessTypes, me }),
      confirm: {
        description: `The violation report for ${row.employeeName ?? "this employee"} will be removed and will no longer be available.`,
      },
      onSelect: () => remove.deleteOvr(row),
    },
  ];
}
