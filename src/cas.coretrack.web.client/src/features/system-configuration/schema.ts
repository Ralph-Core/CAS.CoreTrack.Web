import * as yup from "yup";

/** Mirror the server validators. The server validates too — this is for
 *  immediate feedback, not trust. */

/** A cleared number input yields NaN; the API wants null. */
const optionalNumber = () =>
  yup
    .number()
    .transform((value: number, original: unknown) => (original === "" || Number.isNaN(value) ? null : value))
    .min(0, "Order must be zero or greater.")
    .nullable();

export const systemMenuSchema = yup.object({
  menuName: yup.string().trim().required("Menu name is required.").max(100, "Menu name must be 100 characters or fewer."),
  menuPath: yup.string().trim().required("Menu path is required.").max(200, "Menu path must be 200 characters or fewer."),
  menuIcon: yup.string().trim().max(100, "Icon must be 100 characters or fewer.").nullable(),
  parentMenuId: yup.number().nullable(),
  isParent: yup.boolean().required(),
  isSubParent: yup.boolean().required(),
  displayOrder: optionalNumber(),
  userAccessTypeIds: yup
    .array()
    .of(yup.number().required().min(1))
    .min(1, "Select at least one access type.")
    .required("Select at least one access type."),
  isActive: yup.boolean().required(),
});

export type SystemMenuFormValues = yup.InferType<typeof systemMenuSchema>;

export const systemMenuDefaults: SystemMenuFormValues = {
  menuName: "",
  menuPath: "",
  menuIcon: "",
  parentMenuId: null,
  isParent: false,
  isSubParent: false,
  displayOrder: null,
  userAccessTypeIds: [],
  isActive: true,
};

export const userAccessSchema = yup.object({
  userId: yup.number().min(1, "User is required.").required(),
  userAccessTypeId: yup.number().min(1, "Access type is required.").required(),
  isActive: yup.boolean().required(),
});

export type UserAccessFormValues = yup.InferType<typeof userAccessSchema>;

export const userAccessDefaults: UserAccessFormValues = {
  userId: 0,
  userAccessTypeId: 0,
  isActive: true,
};

export const userAccessTypeSchema = yup.object({
  // Create only; read-only on edit and never sent then. Same pattern as the server.
  accessTypeCode: yup
    .string()
    .trim()
    .required("Code is required.")
    .max(50, "Code must be 50 characters or fewer.")
    .matches(/^[A-Za-z][A-Za-z0-9_]*$/, "Start with a letter; use letters, digits and underscores only."),
  accessTypeName: yup
    .string()
    .trim()
    .required("Name is required.")
    .max(50, "Name must be 50 characters or fewer."),
  displayOrder: optionalNumber(),
  isActive: yup.boolean().required(),
});

export type UserAccessTypeFormValues = yup.InferType<typeof userAccessTypeSchema>;

export const userAccessTypeDefaults: UserAccessTypeFormValues = {
  accessTypeCode: "",
  accessTypeName: "",
  displayOrder: null,
  isActive: true,
};
