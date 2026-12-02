import * as yup from "yup";

/** Mirrors `OvrSetupValidators.cs`: code and name required (trimmed, at most 300), display order optional and not negative. */
const optionalOrder = () =>
  yup
    .number()
    .transform((value: number, original: unknown) => (original === "" || Number.isNaN(value) ? null : value))
    .integer("Display order must be a whole number.")
    .min(0, "Display order cannot be negative.")
    .nullable();

const code = () => yup.string().trim().required("Code is required.").max(300, "Code must be at most 300 characters.");
const name = () => yup.string().trim().required("Name is required.").max(300, "Name must be at most 300 characters.");

export const setupListSchema = yup.object({
  code: code(),
  name: name(),
  description: yup.string().trim().max(500, "Description must be at most 500 characters.").nullable(),
  requiresExplanation: yup.boolean().required(),
  displayOrder: optionalOrder(),
});

export type SetupListFormValues = yup.InferType<typeof setupListSchema>;

export const setupListDefaults: SetupListFormValues = {
  code: "", name: "", description: "", requiresExplanation: false, displayOrder: null,
};

export const offenseItemSchema = yup.object({
  /** 0 = none (a level-wide Others item). */
  violationTypeId: yup.number().required().min(0),
  offenseLevelId: yup.number().typeError("Choose the offense level.").required("Choose the offense level.").min(1, "Choose the offense level."),
  code: code(),
  name: name(),
  description: yup.string().trim().max(500, "Description must be at most 500 characters.").nullable(),
  requiresExplanation: yup.boolean().required(),
  displayOrder: optionalOrder(),
});

export type OffenseItemFormValues = yup.InferType<typeof offenseItemSchema>;

export const offenseItemDefaults: OffenseItemFormValues = {
  violationTypeId: 0, offenseLevelId: 0, code: "", name: "", description: "", requiresExplanation: false, displayOrder: null,
};
