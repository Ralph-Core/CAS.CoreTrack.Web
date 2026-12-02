import { Link } from "react-router-dom";
import { ROUTES } from "@app/routes/routes.config";
import { Button } from "@shared/components/ui/button";
import { PageHeader } from "@shared/components/common/PageHeader";
import { CascadeSection } from "@features/violationReports/components/CascadeSection";
import { EmployeeFormSection, SupervisorSignatureSection } from "@features/violationReports/components/EntrySections";
import { WriteUpsSection } from "@features/violationReports/components/FormSections";
import { useOvrEntryForm } from "@features/violationReports/hooks/useOvrEntryForm";

/**
 * OVR Data Entry (old "OVR DATA ENTRY"): Employee Information with the team leads, Violation Details (the cascade,
 * BR-OVR-001), the four Summaries (BR-OVR-003), an optional Supervisor Signature, Submit.
 */
export default function OvrEntryPage() {
  const entry = useOvrEntryForm();
  return (
    <div className="min-w-0 space-y-2">
      <PageHeader title="Violation Report Data Entry" description="Enter the Ops Violation Report below:" />
      <form noValidate onSubmit={(event) => void entry.submit(event)} aria-label="Violation report data entry">
        <EmployeeFormSection entry={entry} />
        <CascadeSection form={entry.content} cascade={entry.cascade} disabled={entry.isSubmitting} />
        <WriteUpsSection form={entry.content} disabled={entry.isSubmitting} />
        <SupervisorSignatureSection entry={entry} />

        <div className="flex flex-wrap justify-end gap-2 border-t border-border pt-4">
          <Button asChild variant="outline"><Link to={ROUTES.violationReports}>Cancel</Link></Button>
          <Button type="submit" disabled={entry.isSubmitting}>{entry.isSubmitting ? "Submitting..." : "Submit Report"}</Button>
        </div>
      </form>
    </div>
  );
}
