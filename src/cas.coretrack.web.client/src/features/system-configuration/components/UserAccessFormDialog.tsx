import { useEffect } from "react";
import { useForm } from "react-hook-form";
import { yupResolver } from "@hookform/resolvers/yup";
import { toast } from "sonner";
import { FormDialog } from "@shared/components/common/FormDialog";
import { SelectField } from "@shared/components/common/fields";
import { ApiError } from "@shared/api/httpClient";
import { applyServerErrors } from "@shared/lib/applyServerErrors";
import {
  useAvailableUsers,
  userAccessQueries,
  userAccessTypeQueries,
} from "@features/system-configuration/queries";
import {
  userAccessDefaults,
  userAccessSchema,
  type UserAccessFormValues,
} from "@features/system-configuration/schema";
import type { UserAccessDto } from "@features/system-configuration/types";

interface Props {
  open: boolean;
  grant: UserAccessDto | undefined;
  onClose: () => void;
}

export function UserAccessFormDialog({ open, grant, onClose }: Props) {
  const form = useForm<UserAccessFormValues>({
    resolver: yupResolver(userAccessSchema),
    defaultValues: userAccessDefaults,
  });

  const { data: accessTypes } = userAccessTypeQueries.useDropDown();
  const { data: availableUsers } = useAvailableUsers();
  const create = userAccessQueries.useCreate();
  const update = userAccessQueries.useUpdate();

  useEffect(() => {
    form.reset(
      grant
        ? { userId: grant.userId, userAccessTypeId: grant.userAccessTypeId, isActive: grant.isActive }
        : userAccessDefaults,
    );
  }, [grant, open, form]);

  async function onSubmit(values: UserAccessFormValues) {
    try {
      if (grant) {
        await update.mutateAsync({
          id: grant.id,
          payload: { userAccessTypeId: values.userAccessTypeId, isActive: values.isActive },
        });
        toast.success("Access grant updated.");
      } else {
        await create.mutateAsync({ userId: values.userId, userAccessTypeId: values.userAccessTypeId });
        toast.success("Access granted.");
      }
      onClose();
    } catch (error) {
      if (applyServerErrors(form, Object.keys(userAccessSchema.fields), error)) return;
      toast.error(error instanceof ApiError ? error.message : "Something went wrong.");
    }
  }

  const userOptions = (availableUsers ?? []).map((user) => ({ value: user.id, label: user.name }));

  return (
    <FormDialog
      open={open}
      title={grant ? "Edit access grant" : "Grant system access"}
      form={form}
      onSubmit={onSubmit}
      onClose={onClose}
    >
      {grant ? (
        // SelectField has no disabled prop, and a grant's user is never reassigned —
        // the user is shown as read-only text and userId stays in the form state.
        <div className="space-y-1.5">
          <p className="text-sm font-medium">User</p>
          <p className="text-sm text-muted-foreground">
            {grant.userFullName} ({grant.userEmail})
          </p>
        </div>
      ) : (
        <SelectField name="userId" label="User" options={userOptions} numeric />
      )}
      <SelectField
        name="userAccessTypeId"
        label="Access type"
        numeric
        options={(accessTypes ?? []).map((type) => ({ value: type.id, label: type.name }))}
      />
    </FormDialog>
  );
}
