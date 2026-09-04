import { useEffect } from "react";
import { useForm } from "react-hook-form";
import { yupResolver } from "@hookform/resolvers/yup";
import { toast } from "sonner";
import { FormDialog } from "@shared/components/common/FormDialog";
import { TextAreaField, TextField } from "@shared/components/common/fields";
import { ApiError } from "@shared/api/httpClient";
import { categoryQueries } from "@features/categories/queries";
import { categoryDefaults, categorySchema, type CategoryFormValues } from "@features/categories/schema";
import type { CategoryDto } from "@features/categories/types";

interface CategoryFormDialogProps {
  open: boolean;
  category: CategoryDto | undefined;
  onClose: () => void;
}

export function CategoryFormDialog({ open, category, onClose }: CategoryFormDialogProps) {
  const form = useForm<CategoryFormValues>({
    resolver: yupResolver(categorySchema),
    defaultValues: categoryDefaults,
  });

  const create = categoryQueries.useCreate();
  const update = categoryQueries.useUpdate();

  useEffect(() => {
    form.reset(
      category
        ? { name: category.name, description: category.description ?? "", isActive: category.isActive }
        : categoryDefaults,
    );
  }, [category, open, form]);

  async function onSubmit(values: CategoryFormValues) {
    try {
      if (category) {
        await update.mutateAsync({ id: category.id, payload: values });
        toast.success("Category updated.");
      } else {
        await create.mutateAsync({ name: values.name, description: values.description });
        toast.success("Category created.");
      }
      onClose();
    } catch (error) {
      // Map the server's field-keyed 400 back onto the form; anything else is a toast.
      if (error instanceof ApiError && error.isValidation) {
        const schemaFields = new Set(Object.keys(categorySchema.fields));
        const unmapped: string[] = [];
        Object.entries(error.errors ?? {}).forEach(([field, messages]) => {
          const bridged = field.charAt(0).toLowerCase() + field.slice(1);
          // A key the form has no field for (model-level error, or a mismatch) must still
          // reach the user — silently dropping it leaves the dialog open with no explanation.
          if (schemaFields.has(bridged)) {
            form.setError(bridged as keyof CategoryFormValues, { message: messages[0] });
          } else {
            unmapped.push(...messages);
          }
        });
        if (unmapped.length > 0) toast.error(unmapped.join(" "));
        return;
      }
      toast.error(error instanceof ApiError ? error.message : "Something went wrong.");
    }
  }

  return (
    <FormDialog
      open={open}
      title={category ? "Edit category" : "New category"}
      form={form}
      onSubmit={onSubmit}
      onClose={onClose}
    >
      <TextField name="name" label="Name" placeholder="Stationery" />
      <TextAreaField name="description" label="Description" />
    </FormDialog>
  );
}
