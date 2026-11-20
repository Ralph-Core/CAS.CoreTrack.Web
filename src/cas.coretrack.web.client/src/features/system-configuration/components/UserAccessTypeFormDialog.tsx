import { useEffect } from "react";
import { useForm } from "react-hook-form";
import { yupResolver } from "@hookform/resolvers/yup";
import { toast } from "sonner";
import { FormDialog } from "@shared/components/common/FormDialog";
import { NumberField, TextField } from "@shared/components/common/fields";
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
        ? {
            accessTypeCode: accessType.accessTypeCode,
            accessTypeName: accessType.accessTypeName,
            displayOrder: accessType.displayOrder,
            isActive: accessType.isActive,
          }
        : userAccessTypeDefaults,
    );
  }, [accessType, open, form]);

  async function onSubmit(values: UserAccessTypeFormValues) {
    try {
      if (accessType) {
        // The code is read-only after create and is not sent.
        await update.mutateAsync({
          id: accessType.id,
          payload: {
            accessTypeName: values.accessTypeName,
            displayOrder: values.displayOrder,
            isActive: values.isActive,
          },
        });
        toast.success("Access type updated.");
      } else {
        // isActive is update-only; the server sets it to true on create.
        await create.mutateAsync({
          accessTypeCode: values.accessTypeCode,
          accessTypeName: values.accessTypeName,
          displayOrder: values.displayOrder,
        });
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
      {accessType ? (
        <div className="space-y-1.5">
          <p className="text-sm font-medium">Code</p>
          <p className="text-sm text-muted-foreground">{accessType.accessTypeCode}</p>
        </div>
      ) : (
        <TextField name="accessTypeCode" label="Code" placeholder="TEAM_LEAD" />
      )}
      <TextField name="accessTypeName" label="Name" placeholder="Team Lead" />
      <NumberField name="displayOrder" label="Order" />
    </FormDialog>
  );
}
