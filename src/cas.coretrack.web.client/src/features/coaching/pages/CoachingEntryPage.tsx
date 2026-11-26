import { Link } from "react-router-dom";
import { ROUTES } from "@app/routes/routes.config";
import { Button } from "@shared/components/ui/button";
import { PageHeader } from "@shared/components/common/PageHeader";
import {
  EmployeeFormSection, EntryChecklistSection, SupervisorSignatureSection,
} from "@features/coaching/components/EntrySections";
import { AttachmentsFormSection, ConcernFormSection } from "@features/coaching/components/FormSections";
import { useCoachingEntryForm } from "@features/coaching/hooks/useCoachingEntryForm";

/**
 * Coaching Data Entry (old "OPS Employee Coaching Form"): Employee Information, the four checklists with their
 * "Others" text, Concern / Issue / Incident (two rich fields), Supporting Documents, the supervisor's signature,
 * Submit Form. No date field: the coaching date is the server's save date (BR-CCH-003). Required messages show
 * inline on submit; the server repeats every rule.
 */
export default function CoachingEntryPage() {
  const entry = useCoachingEntryForm();

  return (
    <div className="min-w-0 space-y-2">
      <PageHeader title="Coaching Data Entry" description="Enter the coaching data below:" />
      <form noValidate onSubmit={(event) => void entry.submit(event)} aria-label="Coaching data entry">
        <EmployeeFormSection entry={entry} />
        <EntryChecklistSection entry={entry} />
        <ConcernFormSection form={entry.content} disabled={entry.isSubmitting} />
        <AttachmentsFormSection form={entry.content} disabled={entry.isSubmitting} />
        <SupervisorSignatureSection entry={entry} />

        <div className="flex flex-wrap justify-end gap-2 border-t border-border pt-4">
          <Button asChild variant="outline"><Link to={ROUTES.coaching}>Cancel</Link></Button>
          <Button type="submit" disabled={entry.isSubmitting}>
            {entry.isSubmitting ? "Submitting..." : "Submit Form"}
          </Button>
        </div>
      </form>
    </div>
  );
}
