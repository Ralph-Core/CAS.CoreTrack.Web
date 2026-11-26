import { Link } from "react-router-dom";
import { ROUTES } from "@app/routes/routes.config";
import { Button } from "@shared/components/ui/button";
import { PageHeader } from "@shared/components/common/PageHeader";
import { EmployeeInformationSection } from "@features/scorecards/components/EmployeeInformationSection";
import { SummaryReportPreview } from "@features/scorecards/components/SummaryReportPreview";
import {
  ActionPlanFormSection, AssessmentFormSection, EvaluationSummaryFormSection,
} from "@features/performanceEvaluations/components/EntrySections";
import { useEvaluationEntryForm } from "@features/performanceEvaluations/hooks/useEvaluationEntryForm";

/**
 * Evaluation Data Entry (BR-PEV-006; prototype: stacked sections, not tabs): Employee Information
 * inline, the live Summary Report, Performance Assessment (rating scale with the live band, the template
 * sections, the overall), Developmental Action Plan, Evaluation Summary with the supervisor's signature,
 * Submit Evaluation. Required messages show inline on submit; the server repeats every rule and scores.
 */
export default function EvaluationEntryPage() {
  const entry = useEvaluationEntryForm();

  return (
    <div className="min-w-0 space-y-2">
      <PageHeader title="Evaluation Data Entry" description="Enter the evaluation data below:" />
      <form noValidate onSubmit={(event) => void entry.submit(event)} aria-label="Performance evaluation data entry">
        <EmployeeInformationSection
          entry={entry}
          description="Who the evaluation is about, the evaluation date and the period it covers."
        />
        <SummaryReportPreview entry={entry} />
        <AssessmentFormSection entry={entry} />
        <ActionPlanFormSection entry={entry} />
        <EvaluationSummaryFormSection entry={entry} />

        <div className="flex flex-wrap justify-end gap-2 border-t border-border pt-4">
          <Button asChild variant="outline"><Link to={ROUTES.performanceEvaluations}>Cancel</Link></Button>
          <Button type="submit" disabled={entry.isSubmitting}>
            {entry.isSubmitting ? "Submitting..." : "Submit Evaluation"}
          </Button>
        </div>
      </form>
    </div>
  );
}
