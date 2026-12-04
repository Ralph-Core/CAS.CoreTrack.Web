import { cn } from "@shared/lib/cn";
import { PILL_CLASS, SELECTED_CLASS } from "@shared/coretrack/lib/pill";
import { SUMMARY_FILTERS } from "@features/policies/lib/policyRules";
import type { PolicySummaryFilter } from "@features/policies/types";

/** The summary's status filter: All / Acknowledged / Pending as pills (default All, ruling R10). */
export function StatusFilter({ value, onChange }: { value: PolicySummaryFilter; onChange: (next: PolicySummaryFilter) => void }) {
  return (
    <div role="group" aria-label="Status filter" className="flex flex-wrap gap-1">
      {SUMMARY_FILTERS.map((option) => (
        <button
          key={option.value} type="button" className={cn(PILL_CLASS, SELECTED_CLASS)}
          aria-pressed={value === option.value} data-selected={value === option.value || undefined}
          onClick={() => onChange(option.value)}
        >
          {option.label}
        </button>
      ))}
    </div>
  );
}
