import type { FieldValues, Path, UseFormReturn } from "react-hook-form";
import { toast } from "sonner";
import { ApiError } from "@shared/api/httpClient";
import { applyServerErrors } from "@shared/lib/applyServerErrors";

/**
 * A failed save in a setup dialog: 400 field errors onto the fields; a 409 about the code ("already exists", "belongs to a
 * retired ...") onto Code; any other 409 (not an Administrator, pair not mapped, retired reference) as the server's own text.
 */
export function showSetupError<T extends FieldValues>(form: UseFormReturn<T>, fieldNames: Iterable<string>, error: unknown): void {
  if (applyServerErrors(form, fieldNames, error)) return;
  if (error instanceof ApiError && error.status === 409 && /with code '|^Code '.* belongs to a retired/.test(error.message)) {
    form.setError("code" as Path<T>, { message: error.message });
    return;
  }
  toast.error(error instanceof ApiError && error.message ? error.message : "Something went wrong.");
}
