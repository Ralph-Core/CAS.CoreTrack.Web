import type { ReactNode } from "react";
import type { UseFormReturn } from "react-hook-form";
import { FormSection } from "@shared/coretrack/components/FormSection";
import { AttachmentFields } from "@features/coaching/components/AttachmentFields";
import { ChecklistFields } from "@features/coaching/components/ChecklistFields";
import { RichFields } from "@features/coaching/components/RichFields";
import { CONCERN_FIELDS } from "@features/coaching/lib/richFields";
import type { CoachingContentValues } from "@features/coaching/schema";

interface ContentSectionProps {
  form: UseFormReturn<CoachingContentValues>;
  disabled?: boolean;
}

/** The checklists (BR-CCH-001); `children` replaces the tiles while they load or cannot be shown. */
export function ChecklistFormSection({ form, disabled, children }: ContentSectionProps & { children?: ReactNode }) {
  return (
    <FormSection
      title="Coaching Checklist"
      description={'Tick what this coaching covers; none is required. "Others" needs a short explanation.'}
    >
      {children ?? <ChecklistFields form={form} disabled={disabled} />}
    </FormSection>
  );
}

/** Concern / Issue / Incident (ruling R6): two required rich fields. */
export function ConcernFormSection({ form, disabled, ignoreLoadChanges = false }: ContentSectionProps & { ignoreLoadChanges?: boolean }) {
  return (
    <FormSection
      title="Concern / Issue / Incident"
      description="Be specific and include dates and examples. Tables and screenshots can be pasted."
    >
      <RichFields control={form.control} fields={CONCERN_FIELDS} ignoreLoadChanges={ignoreLoadChanges} disabled={disabled} />
    </FormSection>
  );
}

/** Supporting Documents / Additional Files (BR-CCH-003). */
export function AttachmentsFormSection({ form, disabled, existing }: ContentSectionProps & { existing?: ReactNode }) {
  return (
    <FormSection title="Supporting Documents" description="Additional files for this coaching log. PDF only.">
      <AttachmentFields form={form} existing={existing} disabled={disabled} />
    </FormSection>
  );
}
