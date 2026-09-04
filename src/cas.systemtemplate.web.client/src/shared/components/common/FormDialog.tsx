import type { ReactNode } from "react";
import { FormProvider, type FieldValues, type UseFormReturn } from "react-hook-form";
import { Button } from "@shared/components/ui/button";
import {
  Dialog, DialogContent, DialogFooter, DialogHeader, DialogTitle,
} from "@shared/components/ui/dialog";

interface FormDialogProps<TValues extends FieldValues> {
  open: boolean;
  title: string;
  form: UseFormReturn<TValues>;
  submitLabel?: string;
  children: ReactNode;
  onSubmit: (values: TValues) => void | Promise<void>;
  onClose: () => void;
}

/**
 * One dialog shell for every create/edit form: header, form context, footer,
 * pending state. A feature supplies the fields and the submit handler, nothing else.
 */
export function FormDialog<TValues extends FieldValues>({
  open, title, form, submitLabel = "Save", children, onSubmit, onClose,
}: FormDialogProps<TValues>) {
  const { handleSubmit, formState } = form;

  return (
    <Dialog open={open} onOpenChange={(next) => !next && onClose()}>
      <DialogContent className="sm:max-w-lg">
        <DialogHeader>
          <DialogTitle>{title}</DialogTitle>
        </DialogHeader>
        <FormProvider {...form}>
          <form onSubmit={handleSubmit(onSubmit)} className="space-y-4" noValidate>
            {children}
            <DialogFooter>
              <Button type="button" variant="outline" onClick={onClose} disabled={formState.isSubmitting}>
                Cancel
              </Button>
              <Button type="submit" disabled={formState.isSubmitting}>
                {formState.isSubmitting ? "Saving…" : submitLabel}
              </Button>
            </DialogFooter>
          </form>
        </FormProvider>
      </DialogContent>
    </Dialog>
  );
}
