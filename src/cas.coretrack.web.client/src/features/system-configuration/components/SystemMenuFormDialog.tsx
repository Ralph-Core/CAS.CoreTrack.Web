import { useEffect } from "react";
import { useForm } from "react-hook-form";
import { yupResolver } from "@hookform/resolvers/yup";
import { toast } from "sonner";
import { FormDialog } from "@shared/components/common/FormDialog";
import { NumberField, SelectField, TextField } from "@shared/components/common/fields";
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
            userAccessTypeId: menu.userAccessTypeId,
            menuName: menu.menuName,
            menuPath: menu.menuPath,
            menuIcon: menu.menuIcon ?? "",
            // 0 is the "— None —" sentinel in parentOptions below; the SelectField's
            // numeric mode has no representation for null, so null/undefined must be
            // mapped to 0 here or the field falls back to the empty placeholder state.
            parentId: menu.parentId ?? 0,
            isParent: menu.isParent ?? false,
            isSubParent: menu.isSubParent ?? false,
            orderBy: menu.orderBy ?? null,
          }
        : { ...systemMenuDefaults, parentId: 0 },
    );
  }, [menu, open, form]);

  async function onSubmit(values: SystemMenuFormValues) {
    try {
      const payload = {
        ...values,
        menuIcon: values.menuIcon || null,
        // Reverse the 0 = "— None —" sentinel: the server treats parentId as a real
        // FK and only skips the parent-existence check when it is null, not 0.
        parentId: values.parentId ? values.parentId : null,
      };
      if (menu) {
        await update.mutateAsync({ id: menu.id, payload });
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
      <SelectField
        name="userAccessTypeId"
        label="Access type"
        numeric
        options={(accessTypes ?? []).map((type) => ({ value: type.id, label: type.name }))}
      />
      <SelectField name="parentId" label="Parent menu" numeric options={parentOptions} />
      <NumberField name="orderBy" label="Order" />
    </FormDialog>
  );
}
