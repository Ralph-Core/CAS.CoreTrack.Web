import { IconDownload, IconEye, IconSignature } from "@tabler/icons-react";
import type { RowAction } from "@shared/coretrack/components/RowActionsMenu";
import { usePolicyDownload, type PolicyFileTarget } from "@features/policies/hooks/usePolicyDocuments";
import { POLICY_PERMISSIONS } from "@features/policies/lib/policyRules";
import type { PolicyEmployeeStatusDto, PolicySummaryDto } from "@features/policies/types";

/**
 * The summary's row menu (old DocumentSummary.jsx kebab): View Document (that employee's acknowledged copy; the
 * document itself while Pending), Download Document (acknowledged only, the server's `canDownload`), Sign Copy /
 * Re-sign Copy (the server's `canSignCopy`, BR-POL-006).
 */
export function useSummaryRowActions(
  summary: PolicySummaryDto,
  onPreview: (target: PolicyFileTarget) => void,
  onSignCopy: (row: PolicyEmployeeStatusDto) => void,
) {
  const download = usePolicyDownload();
  return (row: PolicyEmployeeStatusDto): RowAction[] => {
    const copy: PolicyFileTarget = {
      id: summary.documentId, documentName: summary.documentName, employeeId: row.employeeId, employeeName: row.employeeName,
    };
    return [
      {
        id: "view", label: "View Document", icon: IconEye, readonly: true,
        onSelect: () => onPreview(row.canDownload ? copy : { id: summary.documentId, documentName: summary.documentName }),
      },
      { id: "download", label: "Download Document", icon: IconDownload, readonly: true, when: row.canDownload, onSelect: () => download(copy) },
      {
        id: "sign-copy", label: row.copySigned ? "Re-sign Copy" : "Sign Copy", icon: IconSignature,
        permission: POLICY_PERMISSIONS.sign, when: row.canSignCopy,
        onSelect: () => onSignCopy(row),
      },
    ];
  };
}
