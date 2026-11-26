import { IconRefresh } from "@tabler/icons-react";
import { Button } from "@shared/components/ui/button";
import {
  Select, SelectContent, SelectItem, SelectTrigger, SelectValue,
} from "@shared/components/ui/select";
import { cn } from "@shared/lib/cn";
import type { DropDownDto } from "@shared/types/api.types";
import { useScorecardBusinessUnits, useScorecardDepartments } from "@features/scorecards/queries";

/** Radix Select cannot hold "", so "no filter" is this sentinel (old PLACEHOLDERS.NONE). */
const NONE = "__none";

interface ScorecardFiltersProps {
  departmentId: number | null;
  businessUnitId: number | null;
  onDepartmentChange: (id: number | null) => void;
  onBusinessUnitChange: (id: number | null) => void;
  onRefresh: () => void;
  isRefreshing?: boolean;
}

interface DepartmentFilterBarProps extends ScorecardFiltersProps {
  /** The module's own scoped lists (each module's dropdown endpoints apply its own scope). */
  departments: readonly DropDownDto[] | undefined;
  businessUnits: readonly DropDownDto[] | undefined;
}

/**
 * The dashboard toolbar beside Search: Select Department, Select Business Unit, Refresh (old
 * ScorecardTable.jsx). The filters are the employee's CURRENT department and team; the lists are
 * limited to employees the caller reaches. Refresh clears both filters and the search.
 */
export function ScorecardFilters(props: ScorecardFiltersProps) {
  const departments = useScorecardDepartments();
  const businessUnits = useScorecardBusinessUnits(props.departmentId);
  return <DepartmentFilterBar {...props} departments={departments.data} businessUnits={businessUnits.data} />;
}

/** The toolbar itself, given the lists; Performance Evaluation passes its own (PEV-scoped) lists. */
export function DepartmentFilterBar({
  departmentId, businessUnitId, onDepartmentChange, onBusinessUnitChange, onRefresh, isRefreshing = false,
  departments, businessUnits,
}: DepartmentFilterBarProps) {
  const toId = (value: string) => (value === NONE ? null : Number(value));

  return (
    <>
      <Select value={departmentId ? String(departmentId) : ""} onValueChange={(value) => onDepartmentChange(toId(value))}>
        <SelectTrigger className="w-48" aria-label="Department filter">
          <SelectValue placeholder="Select Department" />
        </SelectTrigger>
        <SelectContent>
          <SelectItem value={NONE}>Select Department</SelectItem>
          {(departments ?? []).map((option) => (
            <SelectItem key={option.id} value={String(option.id)}>{option.name}</SelectItem>
          ))}
        </SelectContent>
      </Select>

      <Select
        value={businessUnitId ? String(businessUnitId) : ""}
        onValueChange={(value) => onBusinessUnitChange(toId(value))}
        disabled={!departmentId}
      >
        <SelectTrigger className="w-52" aria-label="Business unit filter">
          <SelectValue placeholder="Select Business Unit" />
        </SelectTrigger>
        <SelectContent>
          <SelectItem value={NONE}>Select Business Unit</SelectItem>
          {(businessUnits ?? []).map((option) => (
            <SelectItem key={option.id} value={String(option.id)}>{option.name}</SelectItem>
          ))}
        </SelectContent>
      </Select>

      <Button
        type="button"
        variant="outline"
        size="icon"
        onClick={onRefresh}
        disabled={isRefreshing}
        aria-label="Refresh filters and table"
        title="Refresh filters and table"
      >
        <IconRefresh aria-hidden className={cn(isRefreshing && "animate-spin")} />
      </Button>
    </>
  );
}
