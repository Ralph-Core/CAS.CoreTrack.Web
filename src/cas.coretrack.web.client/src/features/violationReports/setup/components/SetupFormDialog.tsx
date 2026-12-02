import { useEffect } from "react";
import { useForm } from "react-hook-form";
import { yupResolver } from "@hookform/resolvers/yup";
import { toast } from "sonner";
import { FormDialog } from "@shared/components/common/FormDialog";
import { CheckboxField, NumberField, TextAreaField, TextField } from "@shared/components/common/fields";
import { showSetupError } from "@features/violationReports/setup/lib/submitError";
import { listQueries } from "@features/violationReports/setup/queries";
import { useSetupMutations } from "@features/violationReports/setup/hooks/useSetupMutations";
import { LIST_KINDS, listBody } from "@features/violationReports/setup/lib/setupRules";
import { setupListDefaults, setupListSchema, type SetupListFormValues } from "@features/violationReports/setup/schema";
import type { SetupListDto, SetupListKind } from "@features/violationReports/setup/types";

interface Props {
  kind: SetupListKind;
  open: boolean;
  row: SetupListDto | undefined;
  onClose: () => void;
}

/** Create / edit of a violation type, offense level or sanction. A 409 (code already exists, retired code) shows on the Code field. */
export function SetupFormDialog({ kind, open, row, onClose }: Props) {
  const spec = LIST_KINDS[kind];
  const form = useForm<SetupListFormValues>({ resolver: yupResolver(setupListSchema), defaultValues: setupListDefaults });
  const { create, update } = useSetupMutations(listQueries[kind]);

  useEffect(() => {
    form.reset(row
      ? { code: row.code, name: row.name, description: row.description ?? "", requiresExplanation: row.requiresExplanation ?? false, displayOrder: row.displayOrder ?? null }
      : setupListDefaults);
  }, [row, open, form]);

  async function onSubmit(values: SetupListFormValues) {
    try {
      if (row) await update(row.id, listBody(kind, values, row.isActive));
      else await create(listBody(kind, values));
      toast.success(row ? `Saved ${spec.singular}.` : `Added ${spec.singular}.`);
      onClose();
    } catch (error) {
      showSetupError(form, Object.keys(setupListSchema.fields), error);
    }
  }

  return (
    <FormDialog open={open} title={row ? `Edit ${spec.singular}` : `Add ${spec.singular}`} form={form} onSubmit={onSubmit} onClose={onClose}>
      <TextField name="code" label="Code" />
      <TextField name="name" label="Name" />
      {spec.hasDescription ? <TextAreaField name="description" label="Description (optional)" /> : null}
      {spec.hasExplanation ? (
        <CheckboxField name="requiresExplanation" label="Asks for an explanation" description="The report then asks the supervisor to specify." />
      ) : null}
      <NumberField name="displayOrder" label="Display order (optional)" />
    </FormDialog>
  );
}
