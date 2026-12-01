import { IconAlertTriangle } from "@tabler/icons-react";
import { Button } from "@shared/components/ui/button";
import {
  Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle,
} from "@shared/components/ui/dialog";
import { Label } from "@shared/components/ui/label";
import {
  Select, SelectContent, SelectItem, SelectTrigger, SelectValue,
} from "@shared/components/ui/select";
import { PickerLoadError } from "@features/policies/components/PickerLoadError";
import { PickList } from "@features/policies/components/PickList";
import { useAddEmployees } from "@features/policies/hooks/useAddEmployees";

interface AddEmployeeDialogProps {
  documentId: number;
  documentName: string;
  open: boolean;
  onClose: () => void;
}

/** Add Employee (ruling R9): the pickers, then the answer: how many were added and why each other one was skipped. */
export function AddEmployeeDialog({ documentId, documentName, open, onClose }: AddEmployeeDialogProps) {
  const state = useAddEmployees(documentId, open);
  const { outcome, isSubmitting } = state;

  function close() {
    if (isSubmitting) return;
    state.reset();
    onClose();
  }

  return (
    <Dialog open={open} onOpenChange={(next) => !next && close()}>
      <DialogContent className="max-h-[92dvh] overflow-y-auto sm:max-w-lg">
        <DialogHeader>
          <DialogTitle>Add Employee</DialogTitle>
          <DialogDescription className="break-words">Employees who must also acknowledge “{documentName}”.</DialogDescription>
        </DialogHeader>

        <div className="min-w-0 space-y-4">
          <div className="space-y-1.5">
            <Label htmlFor="add-employee-department">Department</Label>
            <Select value={state.departmentId ? String(state.departmentId) : ""} onValueChange={(value) => state.setDepartmentId(Number(value))} disabled={isSubmitting}>
              <SelectTrigger id="add-employee-department" className="w-full"><SelectValue placeholder="Select Department" /></SelectTrigger>
              <SelectContent>
                {(state.departments.data ?? []).map((option) => <SelectItem key={option.id} value={String(option.id)}>{option.name}</SelectItem>)}
              </SelectContent>
            </Select>
            {state.departments.isError ? (
              <PickerLoadError what="the departments" onRetry={() => void state.departments.refetch()} />
            ) : null}
          </div>
          <PickList
            label="Select Employees"
            options={state.employees.options}
            isLoading={state.employees.isLoading}
            loadFailed={state.employees.isError}
            onRetry={state.employees.retry}
            value={state.selected}
            onChange={state.choose}
            disabled={isSubmitting}
            error={state.error}
            emptyMessage="Select a department first."
          />
          <div aria-live="polite">
            {outcome ? (
              <div className="space-y-2 rounded-lg border border-border bg-muted px-4 py-3 text-sm">
                <p className="font-medium">{outcome.summary}</p>
                {outcome.skipped.length > 0 ? (
                  <ul aria-label="Skipped employees" className="space-y-1">
                    {outcome.skipped.map((line) => (
                      <li key={line.employeeId} className="flex items-start gap-2">
                        <IconAlertTriangle aria-hidden className="mt-0.5 size-4 shrink-0 text-amber-700 dark:text-amber-400" />
                        <span><span className="font-medium">{line.name}</span>: {line.reason}</span>
                      </li>
                    ))}
                  </ul>
                ) : null}
              </div>
            ) : null}
          </div>
        </div>

        <DialogFooter>
          <Button type="button" variant="outline" onClick={close} disabled={isSubmitting}>{outcome ? "Done" : "Cancel"}</Button>
          <Button type="button" onClick={() => void state.submit()} disabled={isSubmitting}>{isSubmitting ? "Adding..." : "Add"}</Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
