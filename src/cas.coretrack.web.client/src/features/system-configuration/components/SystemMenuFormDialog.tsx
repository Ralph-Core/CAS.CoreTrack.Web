import { useEffect } from "react";
import { useForm } from "react-hook-form";
import { yupResolver } from "@hookform/resolvers/yup";
import { toast } from "sonner";
import { FormDialog } from "@shared/components/common/FormDialog";
import { CheckboxField, NumberField, SelectField, TextField } from "@shared/components/common/fields";
import { ApiError } from "@shared/api/httpClient";
import { applyServerErrors } from "@shared/lib/applyServerErrors";
import {
  systemMenuQueries,
  userAccessTypeQueries,
} from "@features/system-configuration/queries";
import {
  systemMenuDefaults,
  systemMenuSchema,
  type SystemMenuFormValues,
} from "@features/system-configuration/schema";
import type { SystemMenuDto } from "@features/system-configuration/types";
import { CheckboxGroupField } from "@features/system-configuration/components/CheckboxGroupField";

interface Props {
  open: boolean;
  menu: SystemMenuDto | undefined;
  onClose: () => void;
}

export function SystemMenuFormDialog({ open, menu, onClose }: Props) {
  const form = useForm<SystemMenuFormValues>({
    resolver: yupResolver(systemMenuSchema),
    defaultValues: systemMenuDefaults,
  });

  const { data: accessTypes } = userAccessTypeQueries.useDropDown();
  const { data: menus } = systemMenuQueries.useList();
  const create = systemMenuQueries.useCreate();
  const update = systemMenuQueries.useUpdate();

  useEffect(() => {
    form.reset(
      menu
        ? {
            userAccessTypeIds: menu.userAccessTypeIds,
            menuName: menu.menuName,
            menuPath: menu.menuPath,
            menuIcon: menu.menuIcon ?? "",
            // 0 is the "— None —" sentinel in parentOptions below; the SelectField's
            // numeric mode has no representation for null, so null/undefined must be
            // mapped to 0 here or the field falls back to the empty placeholder state.
            parentMenuId: menu.parentMenuId ?? 0,
            isParent: menu.isParent,
            isSubParent: menu.isSubParent,
            displayOrder: menu.displayOrder,
            isActive: menu.isActive,
          }
        : { ...systemMenuDefaults, parentMenuId: 0 },
    );
  }, [menu, open, form]);

  async function onSubmit(values: SystemMenuFormValues) {
    try {
      const { isActive, ...rest } = values;
      const payload = {
        ...rest,
        userAccessTypeIds: rest.userAccessTypeIds,
        menuIcon: values.menuIcon || null,
        // Reverse the 0 = "— None —" sentinel: the server treats parentMenuId as a real
        // FK and only skips the parent-existence check when it is null, not 0.
        parentMenuId: values.parentMenuId ? values.parentMenuId : null,
      };
      if (menu) {
        await update.mutateAsync({ id: menu.id, payload: { ...payload, isActive } });
        toast.success("Menu updated.");
      } else {
        await create.mutateAsync(payload);
        toast.success("Menu created.");
      }
      onClose();
    } catch (error) {
      if (applyServerErrors(form, Object.keys(systemMenuSchema.fields), error)) return;
      toast.error(error instanceof ApiError ? error.message : "Something went wrong.");
    }
  }

  // A menu cannot be its own parent; the server enforces this too.
  const parentOptions = [
    { value: 0, label: "— None —" },
    ...(menus ?? [])
      .filter((candidate) => candidate.id !== menu?.id)
      .map((candidate) => ({ value: candidate.id, label: candidate.menuName })),
  ];

  return (
    <FormDialog
      open={open}
      title={menu ? "Edit menu" : "New menu"}
      form={form}
      onSubmit={onSubmit}
      onClose={onClose}
    >
      <TextField name="menuName" label="Menu name" placeholder="System Configuration" />
      <TextField name="menuPath" label="Path" placeholder="/system-configuration" />
      <TextField name="menuIcon" label="Icon" placeholder="IconSettings" />
      <CheckboxGroupField
        name="userAccessTypeIds"
        label="Access types"
        options={(accessTypes ?? []).map((type) => ({ value: type.id, label: type.name }))}
      />
      <SelectField name="parentMenuId" label="Parent menu" numeric options={parentOptions} />
      <NumberField name="displayOrder" label="Order" />
      {menu ? <CheckboxField name="isActive" label="Available" /> : null}
    </FormDialog>
  );
}
