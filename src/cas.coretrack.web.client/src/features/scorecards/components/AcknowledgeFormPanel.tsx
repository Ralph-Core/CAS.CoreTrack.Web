import { useId } from "react";
import { Controller } from "react-hook-form";
import { Button } from "@shared/components/ui/button";
import { Label } from "@shared/components/ui/label";
import { Textarea } from "@shared/components/ui/textarea";
import { Panel } from "@features/scorecards/components/RecordPanels";
import { SignatureField } from "@features/scorecards/components/SignatureField";
import { useAcknowledgeForm } from "@features/scorecards/hooks/useAcknowledgeForm";

/** The acknowledgement form: Agent Comments/Commitments, the employee's signature, Submit (old EmployeeAcknowledgement.jsx). */
export function AcknowledgeFormPanel({
  id, version, employeeName,
}: { id: number; version: string; employeeName?: string | null }) {
  const { form, submit, isSubmitting } = useAcknowledgeForm(id, version);
  const { errors } = form.formState;
  const commentsId = useId();

  return (
    <form noValidate onSubmit={(event) => void submit(event)} aria-label="Acknowledge the scorecard">
      <Panel title="Your Acknowledgement">
        <div className="space-y-1.5">
          <Label htmlFor={commentsId}>Agent Comments/Commitments<span aria-hidden className="text-destructive">*</span></Label>
          <Textarea
            id={commentsId} rows={4} placeholder="Enter your comments and commitments..." aria-required
            aria-invalid={errors.agentComments ? true : undefined} {...form.register("agentComments")}
          />
          {errors.agentComments ? <p role="alert" className="text-sm text-destructive">{errors.agentComments.message}</p> : null}
        </div>
        <Controller
          control={form.control}
          name="signature"
          render={({ field, fieldState }) => (
            <SignatureField
              label="Employee Signature"
              value={field.value}
              onChange={field.onChange}
              error={fieldState.error?.message}
              signerName={employeeName}
              signerCaption="Conforme"
              disabled={isSubmitting}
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
