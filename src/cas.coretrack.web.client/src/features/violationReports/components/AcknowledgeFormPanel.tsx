import { Controller } from "react-hook-form";
import { Button } from "@shared/components/ui/button";
import { RichTextField } from "@shared/coretrack/components/RichTextField";
import { Panel } from "@features/scorecards/components/RecordPanels";
import { SignatureField } from "@features/scorecards/components/SignatureField";
import { useAcknowledgeOvrForm } from "@features/violationReports/hooks/useAcknowledgeOvrForm";
import { EMPLOYEE_COMMENTS_FIELD, OVR_RICH_FEATURES, OVR_RICH_LIMITS } from "@features/violationReports/lib/messages";

/**
 * "Your Acknowledgement" (BR-OVR-004): Employee Comments and Commitments (rich text, required), the employee's
 * signature (required), Submit. Once submitted the report is locked for edit.
 */
export function AcknowledgeFormPanel({ id, version, employeeName }: { id: number; version: string; employeeName?: string | null }) {
  const { form, submit, isSubmitting } = useAcknowledgeOvrForm(id, version);
  const spec = EMPLOYEE_COMMENTS_FIELD;

  return (
    <form noValidate onSubmit={(event) => void submit(event)} aria-label="Acknowledge the violation report">
      <Panel title="Your Acknowledgement">
        <p className="text-sm text-muted-foreground">
          Read the report above, then write your comments and commitments and sign. Once submitted, the report can no longer
          be edited.
        </p>
        <Controller
          control={form.control}
          name="employeeCommentsCommitments"
          render={({ field, fieldState }) => (
            <RichTextField
              label={spec.label} required placeholder={spec.placeholder} minHeight="9rem"
              value={field.value} onChange={field.onChange} onBlur={field.onBlur} ref={field.ref}
              error={fieldState.error?.message} readOnly={isSubmitting}
              features={OVR_RICH_FEATURES} limits={OVR_RICH_LIMITS} imageMessages={spec.images}
            />
          )}
        />
        <Controller
          control={form.control}
          name="signature"
          render={({ field, fieldState }) => (
            <SignatureField
              label="Employee Signature" value={field.value} onChange={field.onChange} error={fieldState.error?.message}
              signerName={employeeName} signerCaption="Employee's Name" disabled={isSubmitting}
            />
          )}
        />
        <div className="flex justify-end border-t border-border pt-4">
          <Button type="submit" disabled={isSubmitting}>{isSubmitting ? "Submitting..." : "Submit"}</Button>
        </div>
      </Panel>
    </form>
  );
}
