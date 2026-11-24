import { IconDownload, IconMail, IconSignature } from "@tabler/icons-react";
import { Link } from "react-router-dom";
import { useAuth } from "@app/providers/AuthProvider";
import { Button } from "@shared/components/ui/button";
import { usePermission } from "@shared/hooks/usePermission";
import { useIsReadOnlyView } from "@shared/coretrack/lib/readOnlyView";
import { ScorecardRecordLoader } from "@features/scorecards/components/ScorecardRecordLoader";
import { ScorecardRecordShell } from "@features/scorecards/components/ScorecardRecordShell";
import { useScorecardDocuments } from "@features/scorecards/hooks/useScorecardDocuments";
import {
  SCORECARD_PERMISSIONS, canAcknowledge, emailActionLabel, scorecardAcknowledgePath,
} from "@features/scorecards/lib/scorecardRules";
import type { ScorecardDetailDto } from "@features/scorecards/types";

/** Scorecard detail: the stored record, its Summary Report snapshot (with the SFR3 cards its flags allow) and signatures. */
export default function ScorecardDetailPage() {
  return <ScorecardRecordLoader>{(record) => <ScorecardDetail record={record} />}</ScorecardRecordLoader>;
}

function ScorecardDetail({ record }: { record: ScorecardDetailDto }) {
  const { user } = useAuth();
  const { has } = usePermission();
  const readOnly = useIsReadOnlyView();
  const documents = useScorecardDocuments();
  // Writes are hidden in HR view-only and during an Admin preview; the server refuses them anyway.
  const canEmail = !readOnly && has(SCORECARD_PERMISSIONS.email);
  // BR-SCR-004: only the employee the scorecard is about, while it is unsigned.
  const canSign = !readOnly && has(SCORECARD_PERMISSIONS.acknowledge) && canAcknowledge(record, user?.referenceId);

  return (
    <ScorecardRecordShell
      record={record}
      includeSfr3
      showAgentComments
      actions={
        <>
          <Button variant="outline" size="sm" onClick={() => void documents.download(record)}>
            <IconDownload aria-hidden />
            Download Scorecard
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
            <Link to={scorecardAcknowledgePath(record.id)}>
              <IconSignature aria-hidden />
              Acknowledge Scorecard
            </Link>
          </Button>
        ) : null
      }
    />
  );
}
