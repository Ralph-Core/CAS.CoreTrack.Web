import { Controller, type UseFormReturn } from "react-hook-form";
import { FormSection } from "@shared/coretrack/components/FormSection";
import { RichTextField } from "@shared/coretrack/components/RichTextField";
import type { DropDownDto } from "@shared/types/api.types";
import { ChoiceField } from "@features/scorecards/components/EmployeeInformationSection";
import { OVR_RICH_FEATURES, OVR_RICH_LIMITS, WRITE_UP_FIELDS } from "@features/violationReports/lib/messages";
import type { OvrContentValues } from "@features/violationReports/schema";

interface SectionProps {
  form: UseFormReturn<OvrContentValues>;
  disabled?: boolean;
}

/** A read-only value on a form (Position, and on the edit page the saved employee and department). */
export function ReadOnlyFacts({ fields }: { fields: readonly { label: string; value: string | null | undefined }[] }) {
  return (
    <dl className="grid gap-x-6 gap-y-3 sm:grid-cols-3">
      {fields.map((field) => (
        <div key={field.label} className="min-w-0">
          <dt className="text-sm text-muted-foreground">{field.label}</dt>
          <dd className="mt-0.5 text-sm font-semibold break-words" aria-live="polite">{field.value || "—"}</dd>
        </div>
      ))}
    </dl>
  );
}

/** BR-OVR-002: one or two team leads from the Team Lead picker; the second is optional. */
export function TeamLeadFields({
  form, disabled, teamLeads,
}: SectionProps & { teamLeads: { data?: DropDownDto[]; isLoading: boolean } }) {
  return (
    <div className="grid gap-4 md:grid-cols-2">
      <Controller
        control={form.control}
        name="teamLead1Id"
        render={({ field, fieldState }) => (
          <ChoiceField
            label="Team Lead Name" required value={field.value} options={teamLeads.data} loading={teamLeads.isLoading}
            error={fieldState.error?.message} disabled={disabled} onChange={(id) => field.onChange(id ?? 0)}
          />
        )}
      />
      <Controller
        control={form.control}
        name="teamLead2Id"
        render={({ field, fieldState }) => (
          <ChoiceField
            label="Second Team Lead" value={field.value} options={teamLeads.data} loading={teamLeads.isLoading} clearLabel="None"
            error={fieldState.error?.message} disabled={disabled} onChange={(id) => field.onChange(id ?? 0)}
          />
        )}
      />
    </div>
  );
}

/** BR-OVR-003: the four required write-ups (rich text with tables and images, the Scorecard comment limits). */
export function WriteUpsSection({ form, disabled = false, ignoreLoadChanges = false }: SectionProps & { ignoreLoadChanges?: boolean }) {
  return (
    <FormSection title="Summaries" description="All four are required. They print on the report the employee signs.">
      <div className="min-w-0 space-y-4">
        {WRITE_UP_FIELDS.map((spec) => (
          <Controller
            key={spec.name}
            control={form.control}
            name={spec.name}
            render={({ field, fieldState }) => (
              <RichTextField
                label={spec.label} required placeholder={spec.placeholder} minHeight="8rem"
                value={field.value} onChange={field.onChange} onBlur={field.onBlur} ref={field.ref}
                error={fieldState.error?.message} readOnly={disabled}
                features={OVR_RICH_FEATURES} limits={OVR_RICH_LIMITS} imageMessages={spec.images}
                ignoreLoadChanges={ignoreLoadChanges}
              />
            )}
          />
        ))}
      </div>
    </FormSection>
  );
}
