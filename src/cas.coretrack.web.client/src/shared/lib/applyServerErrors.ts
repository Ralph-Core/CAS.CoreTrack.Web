import type { FieldValues, Path, UseFormReturn } from "react-hook-form";
import { toast } from "sonner";
import { ApiError } from "@shared/api/httpClient";

/**
 * Maps the server's field-keyed 400 envelope back onto a react-hook-form instance.
 *
 * Every create/edit dialog needs this and none of them should own a copy: the shared
 * `FormDialog` removes the dialog boilerplate, and this removes the submit-error
 * boilerplate that used to sit beside it in each feature.
 *
 * Two details are easy to get wrong when re-deriving it per feature, which is why they
 * live here once:
 *
 * - **The PascalCase bridge.** FluentValidation keys its errors by the C# property name
 *   (`Name`, `UnitPrice`); the form's fields are camelCase. Lower-casing the first
 *   character is the whole mapping — the server never nests or path-qualifies these
 *   keys for the flat request DTOs this template's modules use.
 * - **The unmapped fallback.** A key the form has no field for — a model-level error,
 *   or a genuine client/server name mismatch — must still reach the user. Silently
 *   dropping it leaves the dialog open, unchanged, with nothing on screen explaining
 *   why the save did not happen, which reads to the user as a dead button.
 *
 * @param schemaFieldNames the form schema's own field names, e.g. `Object.keys(categorySchema.fields)`.
 * @returns `true` when a validation error was handled, so the caller can `return`;
 *          `false` for anything else, which the caller surfaces its own way.
 */
export function applyServerErrors<TValues extends FieldValues>(
  form: UseFormReturn<TValues>,
  schemaFieldNames: Iterable<string>,
  error: unknown,
): boolean {
  if (!(error instanceof ApiError) || !error.isValidation) return false;

  const fields = new Set(schemaFieldNames);
  const unmapped: string[] = [];

  Object.entries(error.errors ?? {}).forEach(([field, messages]) => {
    const bridged = field.charAt(0).toLowerCase() + field.slice(1);
    if (fields.has(bridged)) {
      form.setError(bridged as Path<TValues>, { message: messages[0] });
    } else {
      unmapped.push(...messages);
    }
  });

  if (unmapped.length > 0) toast.error(unmapped.join(" "));
  return true;
}
