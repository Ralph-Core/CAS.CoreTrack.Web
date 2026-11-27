import { useId } from "react";
import { Controller, useWatch, type UseFormReturn } from "react-hook-form";
import { FormSection } from "@shared/coretrack/components/FormSection";
import type { DropDownDto } from "@shared/types/api.types";
import { ChoiceField } from "@features/scorecards/components/EmployeeInformationSection";
import { DateField } from "@features/pips/components/DateField";
import { IssueCards } from "@features/pips/components/IssueCards";
import { formatWeeks, reviewLengthWeeks } from "@features/pips/lib/reviewLength";
import type { PipContentValues } from "@features/pips/schema";

interface SectionProps {
  form: UseFormReturn<PipContentValues>;
  disabled?: boolean;
}

/** L1 and L2 Manager (ruling R7), both required, from the managers picker (GET dropdowns/managers). */
export function ManagerFields({
  form, disabled, managers,
}: SectionProps & { managers: { data?: DropDownDto[]; isLoading: boolean } }) {
  return (
    <div className="grid gap-4 md:grid-cols-2">
      {(["l1ManagerId", "l2ManagerId"] as const).map((name) => (
        <Controller
          key={name}
          control={form.control}
          name={name}
          render={({ field, fieldState }) => (
            <ChoiceField
              label={name === "l1ManagerId" ? "L1 Manager" : "L2 Manager"} required value={field.value} options={managers.data}
              loading={managers.isLoading} error={fieldState.error?.message} disabled={disabled}
              onChange={(id) => field.onChange(id ?? 0)}
            />
          )}
        />
      ))}
    </div>
  );
}

/**
 * PIP Period & Review (ruling R7): the period with its read-only Review Length (BR-PIP-001: inclusive days / 7,
 * 2 decimals, the server's formula; shown, never sent), the duration, and the 1st (required) and 2nd (optional)
 * month reviews.
 */
export function PeriodFormSection({ form, disabled }: SectionProps) {
  const { errors } = form.formState;
  const [periodStart, periodEnd] = useWatch({ control: form.control, name: ["periodStart", "periodEnd"] });
  const weeks = reviewLengthWeeks(periodStart, periodEnd);
  const lengthId = useId();
  const date = (name: keyof PipContentValues, label: string, required = true) => (
    <DateField
      label={label} required={required} disabled={disabled}
      registration={form.register(name)} error={(errors[name] as { message?: string } | undefined)?.message}
    />
  );

  return (
    <FormSection
      title="PIP Period & Review"
      description="The review length is counted from the PIP period, both dates included, in weeks."
    >
      <div className="grid gap-4 md:grid-cols-3">
        {date("periodStart", "Period Start")}
        {date("periodEnd", "Period End")}
        <div className="min-w-0 space-y-1.5">
          <p id={lengthId} className="text-sm font-medium">Review Length (Weeks)</p>
          <output
            aria-labelledby={lengthId} aria-live="polite"
            className="flex h-9 items-center rounded-md border border-border bg-muted px-3 text-sm tabular-nums"
          >
            {formatWeeks(weeks)}
          </output>
        </div>
      </div>
      <div className="grid gap-4 md:grid-cols-2">
        {date("durationStart", "Duration Start")}
        {date("durationEnd", "Duration End")}
      </div>
      <div className="grid gap-4 md:grid-cols-2">
        {date("firstMonthEndReview", "1st Month Review")}
        {date("secondMonthEndReview", "2nd Month Review", false)}
      </div>
    </FormSection>
  );
}

/** Performance Issues (BR-PIP-002): the cards, each with remove, and "+ Add Another Performance Issue". */
export function IssuesFormSection({
  form, disabled, maxIssues, ignoreLoadChanges = false,
}: SectionProps & { maxIssues: number; ignoreLoadChanges?: boolean }) {
  return (
    <FormSection
      title="Performance Issues"
      description="Describe each issue and its detail. Empty cards are left out; at least one complete issue is required."
    >
      <IssueCards form={form} disabled={disabled} maxIssues={maxIssues} ignoreLoadChanges={ignoreLoadChanges} />
    </FormSection>
  );
}
