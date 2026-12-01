import { IconLayoutGrid, IconRefresh, IconTable } from "@tabler/icons-react";
import { Button } from "@shared/components/ui/button";
import {
  Select, SelectContent, SelectItem, SelectTrigger, SelectValue,
} from "@shared/components/ui/select";
import { cn } from "@shared/lib/cn";
import { PILL_CLASS, SELECTED_CLASS } from "@shared/coretrack/lib/pill";
import type { PolicyDashboard } from "@features/policies/hooks/usePolicyDashboard";
import type { PolicyViewMode } from "@features/policies/lib/policyRules";

/** Radix Select cannot hold "", so "no filter" is this sentinel. */
const NONE = "__none";

const VIEWS: readonly { mode: PolicyViewMode; label: string; icon: typeof IconTable }[] = [
  { mode: "cards", label: "Cards", icon: IconLayoutGrid },
  { mode: "table", label: "Table", icon: IconTable },
];

/** Beside Search: the Department filter (old dashboard), Refresh, and the Cards / Table pill toggle. */
export function PolicyToolbar({ dashboard }: { dashboard: PolicyDashboard }) {
  const { departmentId, departmentOptions, changeDepartment, refresh, isRefreshing, viewMode, changeViewMode } = dashboard;
  return (
    <>
      {departmentOptions ? (
        <Select value={departmentId ? String(departmentId) : ""} onValueChange={(value) => changeDepartment(value === NONE ? null : Number(value))}>
          <SelectTrigger className="w-56" aria-label="Department filter">
            <SelectValue placeholder="Select Department" />
          </SelectTrigger>
          <SelectContent>
            <SelectItem value={NONE}>All departments</SelectItem>
            {departmentOptions.map((option) => (
              <SelectItem key={option.id} value={String(option.id)}>{option.name}</SelectItem>
            ))}
          </SelectContent>
        </Select>
      ) : null}
      <Button
        type="button" variant="outline" size="icon" onClick={refresh} disabled={isRefreshing}
        aria-label="Refresh filters and documents" title="Refresh filters and documents"
      >
        <IconRefresh aria-hidden className={cn(isRefreshing && "animate-spin")} />
      </Button>
      <div role="group" aria-label="View" className="ml-auto flex gap-1">
        {VIEWS.map(({ mode, label, icon: Icon }) => (
          <button
            key={mode} type="button" className={cn(PILL_CLASS, SELECTED_CLASS)}
            aria-pressed={viewMode === mode} data-selected={viewMode === mode || undefined}
            onClick={() => changeViewMode(mode)}
          >
            <Icon aria-hidden className="size-4" />{label}
          </button>
        ))}
      </div>
    </>
  );
}
