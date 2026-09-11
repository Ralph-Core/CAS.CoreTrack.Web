import { useEffect } from "react";
import { useForm } from "react-hook-form";
import { yupResolver } from "@hookform/resolvers/yup";
import { toast } from "sonner";
import { FormDialog } from "@shared/components/common/FormDialog";
import { TextField } from "@shared/components/common/fields";
import { ApiError } from "@shared/api/httpClient";
import { applyServerErrors } from "@shared/lib/applyServerErrors";
import { userAccessTypeQueries } from "@features/system-configuration/queries";
import {
  userAccessTypeDefaults,
  userAccessTypeSchema,
  type UserAccessTypeFormValues,
} from "@features/system-configuration/schema";
import type { UserAccessTypeDto } from "@features/system-configuration/types";

interface Props {
  open: boolean;
  accessType: UserAccessTypeDto | undefined;
  onClose: () => void;
}

export function UserAccessTypeFormDialog({ open, accessType, onClose }: Props) {
  const form = useForm<UserAccessTypeFormValues>({
    resolver: yupResolver(userAccessTypeSchema),
    defaultValues: userAccessTypeDefaults,
  });

  const create = userAccessTypeQueries.useCreate();
  const update = userAccessTypeQueries.useUpdate();

  useEffect(() => {
    form.reset(
      accessType
        ? { accessType: accessType.accessType, isActive: accessType.isActive }
        : userAccessTypeDefaults,
    );
  }, [accessType, open, form]);

  async function onSubmit(values: UserAccessTypeFormValues) {
    try {
      if (accessType) {
        await update.mutateAsync({ id: accessType.id, payload: values });
        toast.success("Access type updated.");
      } else {
        // isActive is update-only; the server sets it to true on create.
        const { isActive: _ignored, ...payload } = values;
        await create.mutateAsync(payload);
        toast.success("Access type created.");
      }
      onClose();
    } catch (error) {
      if (applyServerErrors(form, Object.keys(userAccessTypeSchema.fields), error)) return;
      toast.error(error instanceof ApiError ? error.message : "Something went wrong.");
    }
  }

  return (
    <FormDialog
      open={open}
      title={accessType ? "Edit access type" : "New access type"}
      form={form}
      onSubmit={onSubmit}
      onClose={onClose}
    >
      <TextField name="accessType" label="Name" placeholder="Administrator" />
    </FormDialog>
  );
}
