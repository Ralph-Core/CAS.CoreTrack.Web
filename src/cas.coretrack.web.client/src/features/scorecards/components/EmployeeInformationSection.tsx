import { useId, type ReactNode } from "react";
import { Controller, useWatch, type FieldValues, type UseFormReturn } from "react-hook-form";
import { Input } from "@shared/components/ui/input";
import { Label } from "@shared/components/ui/label";
import {
  Select, SelectContent, SelectItem, SelectTrigger, SelectValue,
} from "@shared/components/ui/select";
import { FormSection } from "@shared/coretrack/components/FormSection";
import { PeriodPicker } from "@shared/coretrack/components/PeriodPicker";
import type { DateRange } from "@shared/coretrack/lib/period";
import type { DropDownDto } from "@shared/types/api.types";

/** The header fields every record entry form shares (Scorecard, Performance Evaluation). */
export interface EmployeeInformationValues extends FieldValues {
  departmentId: number;
  businessUnitId: number | null;
  employeeId: number;
  evaluationDate: string;
  periodStartDate: string;
  periodEndDate: string;
}

interface OptionsQuery {
  data?: DropDownDto[];
  isLoading: boolean;
  isFetching: boolean;
}

/**
 * What the section needs from a module's entry hook (`useScorecardEntryForm`, `useEvaluationEntryForm`):
 * the form, the three pickers' lists and the change handlers that keep them consistent.
 */
export interface EmployeeInformationEntry<TValues extends EmployeeInformationValues = EmployeeInformationValues> {
  form: UseFormReturn<TValues>;
  departments: OptionsQuery;
  businessUnits: OptionsQuery;
  employees: OptionsQuery;
  period: DateRange | null;
  changeDepartment: (id: number) => void;
  changeBusinessUnit: (id: number | null) => void;
  changePeriod: (range: DateRange) => void;
}

const NONE = "__none";

interface ChoiceFieldProps {
  label: string;
  value: number | null;
  options: readonly DropDownDto[] | undefined;
  onChange: (id: number | null) => void;
  required?: boolean;
  /** Adds a first item that clears the choice (the optional Business Unit). */
  clearLabel?: string;
  error?: string;
  disabled?: boolean;
  loading?: boolean;
}

/** One labelled picker of the header (also Coaching's Campaign/Department and Employee Name). */
export function ChoiceField({ label, value, options, onChange, required, clearLabel, error, disabled, loading }: ChoiceFieldProps) {
  const id = useId();
  const list = options ?? [];
  return (
    <div className="space-y-1.5">
      <Label htmlFor={id}>
        {label}
        {required ? <span aria-hidden className="text-destructive">*</span> : null}
      </Label>
      <Select
        value={value && value > 0 ? String(value) : ""}
        onValueChange={(next) => onChange(next === NONE ? null : Number(next))}
        disabled={disabled}
      >
        <SelectTrigger id={id} className="w-full" aria-required={required} aria-invalid={error ? true : undefined}>
          <SelectValue placeholder={loading ? "Loading…" : `Select ${label}`} />
        </SelectTrigger>
        <SelectContent>
          {clearLabel ? <SelectItem value={NONE}>{clearLabel}</SelectItem> : null}
          {list.map((option) => <SelectItem key={option.id} value={String(option.id)}>{option.name}</SelectItem>)}
          {list.length === 0 && !clearLabel ? <SelectItem value={NONE} disabled>No options available</SelectItem> : null}
        </SelectContent>
      </Select>
      {error ? <p role="alert" className="text-sm text-destructive">{error}</p> : null}
    </div>
  );
}

/**
 * Employee Information, inline (prototype; the old portal used a dialog): the old dialog's fields
 * in its order. Campaign/Department, Business Unit (required: the Employee list is that roster team's members), Employee Name, Evaluation Date,
 * Evaluation Period. Shared by Performance Evaluation's entry form, whose values carry the same fields.
 */
export function EmployeeInformationSection<TValues extends EmployeeInformationValues>({
  entry,
  description = "Who the scorecard is about, the evaluation date and the period it covers.",
}: {
  entry: EmployeeInformationEntry<TValues>;
  description?: ReactNode;
}) {
  const { departments, businessUnits, employees } = entry;
  // react-hook-form's types are invariant in the values; this section reads and writes only the header
  // fields, which TValues is constrained to carry, so the form is viewed through that shape.
  const form = entry.form as unknown as UseFormReturn<EmployeeInformationValues>;
  const { errors } = form.formState;
  const [departmentId, businessUnitId] = useWatch({ control: form.control, name: ["departmentId", "businessUnitId"] });
  const dateId = useId();

  return (
    <FormSection title="Employee Information" description={description}>
      <div className="grid gap-4 md:grid-cols-2">
        <ChoiceField
          label="Campaign/Department" required value={departmentId} options={departments.data}
          loading={departments.isLoading} error={errors.departmentId?.message}
          onChange={(id) => entry.changeDepartment(id ?? 0)}
        />
        <ChoiceField
          label="Business Unit" required value={businessUnitId} options={businessUnits.data}
          disabled={!(departmentId > 0)} loading={businessUnits.isLoading} error={errors.businessUnitId?.message}
          onChange={entry.changeBusinessUnit}
        />
      </div>
      <Controller
        control={form.control}
        name="employeeId"
        render={({ field, fieldState }) => (
          <ChoiceField
            label="Employee Name" required value={field.value} options={employees.data}
            disabled={!(departmentId > 0 && businessUnitId !== null && businessUnitId > 0)} loading={employees.isFetching} error={fieldState.error?.message}
            onChange={(id) => field.onChange(id ?? 0)}
          />
        )}
      />
      {/* Side by side as in the prototype: the date on the left, the period (dates, then shortcuts) on the right. */}
      <div className="grid gap-4 md:grid-cols-2">
        <div className="space-y-1.5">
          <Label htmlFor={dateId}>Evaluation Date<span aria-hidden className="text-destructive">*</span></Label>
          <Input
            id={dateId} type="date" aria-required aria-invalid={errors.evaluationDate ? true : undefined}
            {...form.register("evaluationDate")}
          />
          {errors.evaluationDate ? <p role="alert" className="text-sm text-destructive">{errors.evaluationDate.message}</p> : null}
        </div>
        <PeriodPicker
          label="Evaluation Period"
          layout="inline"
          required
          value={entry.period}
          onChange={entry.changePeriod}
          error={errors.periodStartDate?.message ?? errors.periodEndDate?.message}
        />
      </div>
    </FormSection>
  );
}
