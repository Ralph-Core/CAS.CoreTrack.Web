import { IconCheck, IconClock, IconEye, IconPercentage, IconTrash, IconUserPlus, IconUsers } from "@tabler/icons-react";
import { Button } from "@shared/components/ui/button";
import { SummaryTiles, type SummaryTile } from "@shared/coretrack/components/SummaryTiles";
import { useIsReadOnlyView } from "@shared/coretrack/lib/readOnlyView";
import { longDate } from "@features/scorecards/lib/format";
import { AssignmentBadges, ManagementSignedTag } from "@features/policies/components/PolicyBits";
import type { PolicySummaryDto } from "@features/policies/types";

interface SummaryHeaderProps {
  summary: PolicySummaryDto;
  onPreview: () => void;
  onAddEmployee: () => void;
  onDelete: () => void;
}

/**
 * The document (name, assignment badges, created, management indicator, Preview / Add Employee / Delete by the
 * server's flags) and its figures over the whole document (BR-POL-004), whatever the table's filter.
 */
export function SummaryHeader({ summary, onPreview, onAddEmployee, onDelete }: SummaryHeaderProps) {
  const readOnly = useIsReadOnlyView();
  const tiles: SummaryTile[] = [
    { key: "required", label: "Required", value: summary.required, hint: "Employees in the audience", icon: IconUsers },
    { key: "acknowledged", label: "Acknowledged", value: summary.acknowledged, icon: IconCheck, tone: "success" },
    { key: "pending", label: "Pending", value: summary.pending, icon: IconClock, tone: "warning" },
    { key: "progress", label: "Progress", value: `${summary.progress}%`, hint: "Of required employees", icon: IconPercentage },
  ];

  return (
    <div className="space-y-4">
      <section aria-label="Document" className="space-y-3 rounded-xl bg-card p-4 text-card-foreground ring-1 ring-foreground/10">
        <div className="flex flex-wrap items-start justify-between gap-3">
          <div className="min-w-0 space-y-2">
            <p className="text-xs font-medium tracking-wider text-muted-foreground uppercase">Document ID - {summary.documentId}</p>
            <h2 className="text-lg leading-snug font-semibold break-words">{summary.documentName}</h2>
            <AssignmentBadges level={summary.assignmentLevel} targets={summary.targets} />
            <p className="flex flex-wrap items-center gap-x-4 gap-y-1 text-xs text-muted-foreground">
              <span>Published {longDate(summary.createdAt)}</span>
              <ManagementSignedTag signed={summary.managementSigned} />
            </p>
          </div>
          <div className="flex flex-wrap gap-2">
            <Button variant="outline" size="sm" onClick={onPreview}><IconEye aria-hidden />Preview Document</Button>
            {!readOnly && summary.canAddEmployees ? (
              <Button size="sm" onClick={onAddEmployee}><IconUserPlus aria-hidden />Add Employee</Button>
            ) : null}
            {!readOnly && summary.canDelete ? (
              <Button variant="outline" size="sm" className="text-destructive" onClick={onDelete}><IconTrash aria-hidden />Delete</Button>
            ) : null}
          </div>
        </div>
      </section>
      <SummaryTiles label="Acknowledgement summary" tiles={tiles} />
    </div>
  );
}
