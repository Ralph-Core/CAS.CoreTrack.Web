import { useEffect } from "react";
import { useForm } from "react-hook-form";
import { yupResolver } from "@hookform/resolvers/yup";
import { toast } from "sonner";
import { FormDialog } from "@shared/components/common/FormDialog";
import { Input } from "@shared/components/ui/input";
import { Label } from "@shared/components/ui/label";
import { ApiError } from "@shared/api/httpClient";
import { applyServerErrors } from "@shared/lib/applyServerErrors";
import { isStale, useInvalidateFileManager } from "@features/fileManager/queries";
import { nameSchema, type NameFormValues } from "@features/fileManager/schema";

interface NameDialogProps {
  open: boolean;
  title: string;
  label: string;
  submitLabel: string;
  /** Starting text (the base name when renaming). */
  initial: string;
  /** Shown after the field, not editable: a file's extension (the server refuses an extension change). */
  suffix?: string;
  /** Sends the name; rejects with the server's `ApiError`. */
  onSubmit: (name: string) => Promise<unknown>;
  onClose: () => void;
}

/**
 * New Folder and Rename: one name field. The server's 400 lands on the field (`applyServerErrors`); its 409
 * ("A folder with the same name already exists.") shows under the field too and the dialog stays open; a 404
 * (the item is gone) toasts, refetches and closes.
 */
export function NameDialog({ open, title, label, submitLabel, initial, suffix, onSubmit, onClose }: NameDialogProps) {
  const form = useForm<NameFormValues>({ resolver: yupResolver(nameSchema), defaultValues: { name: initial } });
  const invalidate = useInvalidateFileManager();
  useEffect(() => { if (open) form.reset({ name: initial }); }, [open, initial, form]);

  async function submit(values: NameFormValues) {
    try {
      await onSubmit(values.name);
      onClose();
    } catch (error) {
      if (applyServerErrors(form, ["name"], error)) return;
      if (error instanceof ApiError && error.status === 404) {
        toast.error(error.message);
        void invalidate();
        onClose();
      } else if (error instanceof ApiError && isStale(error)) {
        form.setError("name", { message: error.message });
      } else {
        toast.error(error instanceof Error ? error.message : "Something went wrong. Please try again.");
      }
    }
  }

  const error = form.formState.errors.name?.message;
  return (
    <FormDialog open={open} title={title} form={form} submitLabel={submitLabel} onSubmit={submit} onClose={onClose}>
      <div className="space-y-1.5">
        <Label htmlFor="fmg-name">{label}</Label>
        <div className="flex items-center gap-2">
          <Input id="fmg-name" autoComplete="off" aria-invalid={error ? true : undefined} aria-describedby={error ? "fmg-name-error" : undefined}
            {...form.register("name")} />
          {suffix ? <span className="shrink-0 rounded-md border bg-muted px-2 py-1.5 text-sm text-muted-foreground" aria-label={`Extension ${suffix}`}>{suffix}</span> : null}
        </div>
        {error ? <p id="fmg-name-error" role="alert" className="text-sm text-destructive">{error}</p> : null}
      </div>
    </FormDialog>
  );
}
