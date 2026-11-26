import { Controller } from "react-hook-form";
import { Button } from "@shared/components/ui/button";
import { Panel } from "@features/scorecards/components/RecordPanels";
import { SignatureField } from "@features/scorecards/components/SignatureField";
import { RichFields } from "@features/coaching/components/RichFields";
import { useAcknowledgeCoachingForm } from "@features/coaching/hooks/useAcknowledgeCoachingForm";
import { ACKNOWLEDGE_FIELDS } from "@features/coaching/lib/richFields";

/**
 * "Your Acknowledgement" (old EmployeeAcknowledgement.jsx): Employee Response, Employee Commitment (both rich
 * text, required), the employee's signature, Submit (BR-CCH-004).
 */
export function AcknowledgeFormPanel({
  id, version, employeeName,
}: { id: number; version: string; employeeName?: string | null }) {
  const { form, submit, isSubmitting } = useAcknowledgeCoachingForm(id, version);

  return (
    <form noValidate onSubmit={(event) => void submit(event)} aria-label="Acknowledge the coaching log">
      <Panel title="Your Acknowledgement">
        <p className="text-sm text-muted-foreground">
          Read the coaching log above, then write your response and your commitment and sign. Once submitted, the log is
          locked.
        </p>
        <RichFields control={form.control} fields={ACKNOWLEDGE_FIELDS} disabled={isSubmitting} />
        <Controller
          control={form.control}
          name="signature"
          render={({ field, fieldState }) => (
            <SignatureField
              label="Employee Signature" value={field.value} onChange={field.onChange} error={fieldState.error?.message}
              signerName={employeeName} signerCaption="Conforme" disabled={isSubmitting}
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
