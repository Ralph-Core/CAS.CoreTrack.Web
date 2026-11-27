import { useId } from "react";
import { IconPlus, IconTrash } from "@tabler/icons-react";
import { Controller, useFieldArray, type UseFormReturn } from "react-hook-form";
import { Button } from "@shared/components/ui/button";
import { RichTextField } from "@shared/coretrack/components/RichTextField";
import { ISSUE_DETAILS_MESSAGES, ISSUE_MESSAGES, PIP_RICH_FEATURES, PIP_RICH_LIMITS } from "@features/pips/lib/messages";
import type { PipContentValues } from "@features/pips/schema";

interface IssueCardsProps {
  form: UseFormReturn<PipContentValues>;
  maxIssues: number;
  disabled?: boolean;
  /** The edit form: a saved value Quill rewrites on load must not mark the form changed. */
  ignoreLoadChanges?: boolean;
}

const FIELDS = [
  { key: "issue", label: "Performance Issue", placeholder: "Enter the performance issue...", messages: ISSUE_MESSAGES, minHeight: "5rem" },
  {
    key: "issueDetails", label: "Performance Issue Detail", placeholder: "Enter the details, dates and examples...",
    messages: ISSUE_DETAILS_MESSAGES, minHeight: "8rem",
  },
] as const;

/**
 * The issue cards (old DataEntry.jsx): "Performance Issue #n" with two rich-text editors (tables and pasted
 * screenshots), a remove button on every card, and "+ Add Another Performance Issue" up to the server's cap.
 * The card count is announced politely as it changes.
 */
export function IssueCards({ form, maxIssues, disabled = false, ignoreLoadChanges = false }: IssueCardsProps) {
  const { fields, append, remove } = useFieldArray({ control: form.control, name: "issues" });
  const errors = form.formState.errors.issues;
  const listError = errors?.message ?? errors?.root?.message;
  const errorId = useId();
  const atCap = fields.length >= maxIssues;

  return (
    <div className="min-w-0 space-y-4">
      <p className="sr-only" aria-live="polite">{`${fields.length} performance issue card${fields.length === 1 ? "" : "s"}`}</p>
      {fields.map((card, index) => (
        <section
          key={card.id}
          aria-label={`Performance Issue #${index + 1}`}
          className="min-w-0 space-y-4 rounded-xl border border-border bg-card p-4"
        >
          <div className="flex items-center justify-between gap-2">
            <h3 className="text-sm font-semibold">Performance Issue #{index + 1}</h3>
            <Button
              type="button" variant="ghost" size="icon-sm" disabled={disabled}
              aria-label={`Remove Performance Issue #${index + 1}`} onClick={() => remove(index)}
            >
              <IconTrash aria-hidden />
            </Button>
          </div>
          {FIELDS.map((spec) => (
            <Controller
              key={spec.key}
              control={form.control}
              name={`issues.${index}.${spec.key}`}
              render={({ field, fieldState }) => (
                <RichTextField
                  label={spec.label} placeholder={spec.placeholder} minHeight={spec.minHeight}
                  value={field.value ?? ""} onChange={field.onChange} onBlur={field.onBlur} ref={field.ref}
                  error={fieldState.error?.message} readOnly={disabled}
                  features={PIP_RICH_FEATURES} limits={PIP_RICH_LIMITS} imageMessages={spec.messages.images}
                  ignoreLoadChanges={ignoreLoadChanges}
                />
              )}
            />
          ))}
        </section>
      ))}
      {fields.length === 0 ? <p className="text-sm text-muted-foreground">No performance issue cards. Add one below.</p> : null}
      {listError ? <p id={errorId} role="alert" className="text-sm text-destructive">{listError}</p> : null}
      <Button
        type="button" variant="outline" disabled={disabled || atCap} aria-describedby={listError ? errorId : undefined}
        onClick={() => append({ issue: "", issueDetails: "" }, { shouldFocus: false })}
      >
        <IconPlus aria-hidden />
        Add Another Performance Issue
      </Button>
      {atCap ? <p className="text-sm text-muted-foreground">A PIP holds at most {maxIssues} performance issues.</p> : null}
    </div>
  );
}
