import { useEffect } from "react";
import { useForm, useWatch } from "react-hook-form";
import { yupResolver } from "@hookform/resolvers/yup";
import { toast } from "sonner";
import { FormDialog } from "@shared/components/common/FormDialog";
import { CheckboxField, NumberField, SelectField, TextAreaField, TextField } from "@shared/components/common/fields";
import { showSetupError } from "@features/violationReports/setup/lib/submitError";
import { useSetupMutations } from "@features/violationReports/setup/hooks/useSetupMutations";
import { isPairMapped, itemBody, itemViolationProblem } from "@features/violationReports/setup/lib/setupRules";
import { offenseItemDefaults, offenseItemSchema, type OffenseItemFormValues } from "@features/violationReports/setup/schema";
import { offenseItemQueries } from "@features/violationReports/setup/queries";
import type { LevelMapDto, OffenseItemDto, SetupListDto } from "@features/violationReports/setup/types";

interface Props {
  open: boolean;
  row: OffenseItemDto | undefined;
  violations: readonly SetupListDto[];
  levels: readonly SetupListDto[];
  levelMap: readonly LevelMapDto[];
  onClose: () => void;
}

const NONE = 0;

/** Create / edit of a policy violation (offense item). BR-OVR-006: the violation may be empty only for a level-wide "Others" item that asks for an explanation; the pair must be mapped. */
export function ItemFormDialog({ open, row, violations, levels, levelMap, onClose }: Props) {
  const form = useForm<OffenseItemFormValues>({ resolver: yupResolver(offenseItemSchema), defaultValues: offenseItemDefaults });
  const { create, update } = useSetupMutations(offenseItemQueries);
  const [violationId, levelId] = useWatch({ control: form.control, name: ["violationTypeId", "offenseLevelId"] });

  useEffect(() => {
    form.reset(row
      ? {
          violationTypeId: row.violationTypeId ?? NONE, offenseLevelId: row.offenseLevelId ?? 0, code: row.code, name: row.name,
          description: row.description ?? "", requiresExplanation: row.requiresExplanation, displayOrder: row.displayOrder ?? null,
        }
      : offenseItemDefaults);
  }, [row, open, form]);

  // Available rows to pick from; the row's own (possibly retired) violation and level stay so an edit can keep them.
  const pick = (rows: readonly SetupListDto[], keep: number | null | undefined) =>
    rows.filter((r) => r.isActive || r.id === keep).map((r) => ({ value: r.id, label: r.isActive ? r.name : `${r.name} (retired)` }));
  const unmapped = violationId > 0 && levelId > 0 && !isPairMapped(levelMap, violationId, levelId);

  async function onSubmit(values: OffenseItemFormValues) {
    const violationTypeId = values.violationTypeId === NONE ? null : values.violationTypeId;
    const problem = itemViolationProblem(violationTypeId, values.requiresExplanation);
    if (problem) { form.setError("violationTypeId", { message: problem }); return; }
    if (violationTypeId !== null && !isPairMapped(levelMap, violationTypeId, values.offenseLevelId)) {
      form.setError("offenseLevelId", { message: "This violation and level are not mapped yet. Add the pair on the Violation × Level tab first." });
      return;
    }
    const body = itemBody({ ...values, violationTypeId });
    try {
      if (row) await update(row.id, { ...body, isActive: row.isActive });
      else await create(body);
      toast.success(row ? "Saved policy violation." : "Added policy violation.");
      onClose();
    } catch (error) {
      showSetupError(form, Object.keys(offenseItemSchema.fields), error);
    }
  }

  return (
    <FormDialog open={open} title={row ? "Edit policy violation" : "Add policy violation"} form={form} onSubmit={onSubmit} onClose={onClose}>
      <SelectField
        name="violationTypeId" label="Violation" numeric
        options={[{ value: NONE, label: "None (level-wide \"Others\")" }, ...pick(violations, row?.violationTypeId)]}
      />
      <SelectField name="offenseLevelId" label="Offense level" numeric options={pick(levels, row?.offenseLevelId)} />
      {unmapped ? <p role="status" className="text-sm text-muted-foreground">This pair is not mapped yet. Map it on the Violation {"×"} Level tab before saving.</p> : null}
      <TextField name="code" label="Code" />
      <TextField name="name" label="Policy violation" />
      <TextAreaField name="description" label="Description (optional)" />
      <CheckboxField name="requiresExplanation" label="Asks for an explanation" description="The report asks the supervisor to specify. Needed for a level-wide Others item." />
      <NumberField name="displayOrder" label="Display order (optional)" />
    </FormDialog>
  );
}
