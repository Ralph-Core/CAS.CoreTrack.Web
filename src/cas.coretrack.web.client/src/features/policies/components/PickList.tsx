import { useId, useState } from "react";
import { Button } from "@shared/components/ui/button";
import { Checkbox } from "@shared/components/ui/checkbox";
import { Input } from "@shared/components/ui/input";
import { Skeleton } from "@shared/components/ui/skeleton";
import { cn } from "@shared/lib/cn";
import type { DropDownDto } from "@shared/types/api.types";
import { filterOptions, pickerSubject, toggleId } from "@features/policies/lib/options";
import { PickerLoadError } from "@features/policies/components/PickerLoadError";

interface PickListProps {
  /** Visible label (the fieldset legend), e.g. "Select Departments". */
  label: string;
  options: readonly DropDownDto[];
  value: readonly number[];
  onChange: (next: number[]) => void;
  isLoading?: boolean;
  disabled?: boolean;
  error?: string;
  /** The list failed to load: an error with Retry is shown in its place (never an empty list). */
  onRetry?: () => void;
  loadFailed?: boolean;
  /** Shown when there is nothing to pick, e.g. "Select a department first." */
  emptyMessage?: string;
}

/**
 * A searchable checkbox list for picking several entries (departments, business units, employees). A fieldset of
 * native-behaving checkboxes: Tab moves through them, Space toggles; the count is announced politely.
 */
export function PickList({
  label, options, value, onChange, isLoading = false, disabled = false, error, emptyMessage = "Nothing to choose from.",
  loadFailed = false, onRetry,
}: PickListProps) {
  const baseId = useId();
  const [query, setQuery] = useState("");
  const shown = filterOptions(options, query);
  const order = options.map((option) => option.id);

  return (
    <fieldset className="min-w-0 space-y-2" aria-describedby={error ? `${baseId}-error` : undefined}>
      <legend className="text-sm font-medium">{label}</legend>
      <div className="flex items-center gap-2">
        <Input
          value={query}
          onChange={(event) => setQuery(event.target.value)}
          placeholder="Search…"
          aria-label={`Search ${label.replace(/^Select /, "").toLowerCase()}`}
          disabled={disabled || options.length === 0}
          className="h-8"
        />
        <span aria-live="polite" className="shrink-0 text-xs text-muted-foreground tabular-nums">{value.length} selected</span>
        {value.length > 0 ? (
          <Button type="button" variant="ghost" size="sm" disabled={disabled} onClick={() => onChange([])}>Clear</Button>
        ) : null}
      </div>
      <div className={cn("max-h-48 overflow-y-auto rounded-lg border bg-background p-1", error ? "border-destructive/60" : "border-border")}>
        {loadFailed && !isLoading && onRetry ? (
          <PickerLoadError what={pickerSubject(label)} onRetry={onRetry} />
        ) : isLoading ? (
          <div className="space-y-2 p-2" aria-busy="true"><Skeleton className="h-4 w-2/3" /><Skeleton className="h-4 w-1/2" /></div>
        ) : shown.length === 0 ? (
          <p className="p-2 text-sm text-muted-foreground">{options.length === 0 ? emptyMessage : "No matches."}</p>
        ) : (
          <ul className="space-y-0.5">
            {shown.map((option) => {
              const id = `${baseId}-${option.id}`;
              const checked = value.includes(option.id);
              return (
                <li key={option.id}>
                  <label htmlFor={id} className={cn("flex items-center gap-2 rounded-md px-2 py-1.5 text-sm", disabled ? "opacity-60" : "cursor-pointer hover:bg-muted")}>
                    <Checkbox
                      id={id}
                      checked={checked}
                      disabled={disabled}
                      onCheckedChange={(next) => onChange(toggleId(order, value, option.id, next === true))}
                    />
                    <span className="min-w-0 break-words">{option.name}</span>
                  </label>
                </li>
              );
            })}
          </ul>
        )}
      </div>
      {error ? <p id={`${baseId}-error`} className="text-sm text-destructive">{error}</p> : null}
    </fieldset>
  );
}
