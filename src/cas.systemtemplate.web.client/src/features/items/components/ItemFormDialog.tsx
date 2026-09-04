import { useEffect } from "react";
import { useForm } from "react-hook-form";
import { yupResolver } from "@hookform/resolvers/yup";
import { toast } from "sonner";
import { FormDialog } from "@shared/components/common/FormDialog";
import { NumberField, SelectField, TextAreaField, TextField } from "@shared/components/common/fields";
import { ApiError } from "@shared/api/httpClient";
import { categoryQueries } from "@features/categories/queries";
import { itemQueries } from "@features/items/queries";
import { itemDefaults, itemSchema, type ItemFormValues } from "@features/items/schema";
import { ITEM_STATUS_LABELS, type ItemDto, type ItemStatusValue } from "@features/items/types";

interface ItemFormDialogProps {
  open: boolean;
  item: ItemDto | undefined;
  onClose: () => void;
}

export function ItemFormDialog({ open, item, onClose }: ItemFormDialogProps) {
  const form = useForm<ItemFormValues>({ resolver: yupResolver(itemSchema), defaultValues: itemDefaults });
  const { data: categories } = categoryQueries.useDropDown();
  const create = itemQueries.useCreate();
  const update = itemQueries.useUpdate();

  useEffect(() => {
    form.reset(
      item
        ? {
            name: item.name,
            description: item.description ?? "",
            categoryId: item.categoryId,
            unitPrice: item.unitPrice,
            quantity: item.quantity,
            status: item.status,
            isActive: item.isActive,
          }
        : itemDefaults,
    );
  }, [item, open, form]);

  async function onSubmit(values: ItemFormValues) {
    try {
      if (item) {
        // yup's .oneOf() narrows the runtime check but not NumberSchema's inferred type,
        // so `status` comes back as `number` here — safe to assert since the schema
        // already restricts it to ItemStatus's members.
        await update.mutateAsync({
          id: item.id,
          payload: { ...values, status: values.status as ItemStatusValue },
        });
        toast.success("Item updated.");
      } else {
        const { isActive: _ignored, ...payload } = values;
        await create.mutateAsync({ ...payload, status: payload.status as ItemStatusValue });
        toast.success("Item created.");
      }
      onClose();
    } catch (error) {
      // Map the server's field-keyed 400 back onto the form; anything else is a toast.
      if (error instanceof ApiError && error.isValidation) {
        const schemaFields = new Set(Object.keys(itemSchema.fields));
        const unmapped: string[] = [];
        Object.entries(error.errors ?? {}).forEach(([field, messages]) => {
          const bridged = field.charAt(0).toLowerCase() + field.slice(1);
          // A key the form has no field for (model-level error, or a mismatch) must still
          // reach the user — silently dropping it leaves the dialog open with no explanation.
          if (schemaFields.has(bridged)) {
            form.setError(bridged as keyof ItemFormValues, { message: messages[0] });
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
      title={item ? "Edit item" : "New item"}
      form={form}
      onSubmit={onSubmit}
      onClose={onClose}
    >
      <TextField name="name" label="Name" />
      <TextAreaField name="description" label="Description" />
      <SelectField
        name="categoryId"
        label="Category"
        numeric
        options={(categories ?? []).map((option) => ({ value: option.id, label: option.name }))}
      />
      <div className="grid grid-cols-2 gap-3">
        <NumberField name="unitPrice" label="Unit price" step="0.01" />
        <NumberField name="quantity" label="Quantity" />
      </div>
      <SelectField
        name="status"
        label="Status"
        numeric
        options={Object.entries(ITEM_STATUS_LABELS).map(([value, label]) => ({ value: Number(value), label }))}
      />
    </FormDialog>
  );
}
