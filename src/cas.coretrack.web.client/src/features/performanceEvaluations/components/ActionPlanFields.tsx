import { Controller, type Control } from "react-hook-form";
import { RichTextField } from "@shared/coretrack/components/RichTextField";
import { RichTextView } from "@shared/coretrack/components/RichTextView";
import { ACTION_PLAN_FEATURES, ACTION_PLAN_FIELDS, ACTION_PLAN_LIMITS } from "@features/performanceEvaluations/lib/actionPlan";
import type { EvaluationEditValues } from "@features/performanceEvaluations/schema";

type ActionPlanValues = Pick<EvaluationEditValues, "strengths" | "areasForImprovement" | "additionalRemarks">;

interface ActionPlanFieldsProps {
  /** Given while editable: the three editors bind to the form. */
  control?: Control<EvaluationEditValues>;
  /** The saved values, shown read-only when there is no `control`. */
  values?: Partial<Record<keyof ActionPlanValues, string | null | undefined>>;
}

/**
 * Developmental Action Plan (BR-PEV-006): Strengths and Areas for Improvement required, Additional
 * Remarks optional, each a rich-text editor with tables and images (the server sanitises and checks the
 * limits again). Read-only, each saved value shows through RichTextView, which sanitises it.
 */
export function ActionPlanFields({ control, values }: ActionPlanFieldsProps) {
  return (
    <div className="min-w-0 space-y-4">
      {ACTION_PLAN_FIELDS.map((field) =>
        control ? (
          <Controller
            key={field.name}
            control={control}
            name={field.name}
            render={({ field: input, fieldState }) => (
              <RichTextField
                label={field.label} required={field.required} placeholder={field.placeholder} minHeight="8rem"
                value={input.value} onChange={input.onChange} onBlur={input.onBlur} ref={input.ref}
                error={fieldState.error?.message}
                features={ACTION_PLAN_FEATURES} limits={ACTION_PLAN_LIMITS} imageMessages={field.images}
                // A saved value Quill rewrites on load must not mark the detail page's edit form changed.
                ignoreLoadChanges
              />
            )}
          />
        ) : (
          <div key={field.name} className="min-w-0 space-y-1.5">
            <p className="text-sm font-medium">{field.label}</p>
            <RichTextView value={values?.[field.name]} className="rounded-lg bg-muted px-4 py-3" />
          </div>
        ),
      )}
    </div>
  );
}
