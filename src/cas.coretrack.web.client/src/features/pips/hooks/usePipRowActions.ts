import { IconDownload, IconEye, IconPlus, IconSignature, IconTrash } from "@tabler/icons-react";
import { useNavigate } from "react-router-dom";
import { useAuth } from "@app/providers/AuthProvider";
import type { RowAction } from "@shared/coretrack/components/RowActionsMenu";
import { usePipDelete, usePipPdf } from "@features/pips/hooks/usePipDocuments";
import {
  PIP_PERMISSIONS, canOfferAddCheckIn, canOfferDelete, hasSomethingToSign, pipAcknowledgePath, pipPath,
} from "@features/pips/lib/pipRules";
import type { PipListItemDto } from "@features/pips/types";

/**
 * The row menu (old dashboard menu): View PIP Detail, Add Weekly Check-in (opens the modal through
 * `onAddCheckIn`), Download PIP Document, then Delete PIP Record last and red, with confirmation (BR-SIG-004).
 * RowActionsMenu drops what the permission or the read-only view rules out; `mine` adds Review and Sign for My
 * records and leaves out the manager's actions. A row has no per-viewer flags (only `hasEmployeeSignature`, for
 * Delete), so Add and Delete follow the role table as far as a row can tell (`lib/pipRules.ts`); the server
 * refuses the rest and the menu shows its message.
 */
export function usePipRowActions({
  mine = false, onAddCheckIn,
}: { mine?: boolean; onAddCheckIn?: (row: PipListItemDto) => void }) {
  const navigate = useNavigate();
  const { user, accessTypes } = useAuth();
  const pdf = usePipPdf();
  const remove = usePipDelete();
  const me = user?.referenceId;

  return (row: PipListItemDto): RowAction[] => [
    {
      id: "sign", label: "Review and Sign", icon: IconSignature,
      permission: PIP_PERMISSIONS.acknowledge,
      when: mine && hasSomethingToSign(row, me), // BR-ACC-002: the PIP's employee, while something waits
      onSelect: () => void navigate(pipAcknowledgePath(row.id)),
    },
    {
      id: "view", label: "View PIP Detail", icon: IconEye, readonly: true,
      onSelect: () => void navigate(pipPath(row.id)),
    },
    {
      id: "check-in", label: "Add Weekly Check-in", icon: IconPlus,
      permission: PIP_PERMISSIONS.edit,
      // BR-PIP-005: Admin/OM/BPM or the PIP's creator, signed or not; never the employee it is about.
      when: !mine && onAddCheckIn !== undefined && canOfferAddCheckIn(row, { accessTypes, me }),
      onSelect: () => onAddCheckIn?.(row),
    },
    {
      id: "download", label: "Download PIP Document", icon: IconDownload, readonly: true,
      onSelect: () => pdf(row),
    },
    {
      id: "delete", label: "Delete PIP Record", icon: IconTrash, destructive: true,
      permission: PIP_PERMISSIONS.delete,
      // BR-PIP-008: Admin/OM/BPM any PIP, even signed; DL/STL/TL their own while the employee has signed neither the
      // PIP nor any live check-in (the row's hasEmployeeSignature).
      when: !mine && canOfferDelete(row, { accessTypes, me }),
      confirm: {
        description: `The PIP record for ${row.employeeName ?? "this employee"} will be removed and will no longer be available.`,
      },
      onSelect: () => remove.deletePip(row),
    },
  ];
}
