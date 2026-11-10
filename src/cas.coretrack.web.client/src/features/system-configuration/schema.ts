import * as yup from "yup";

/** Mirror the server validators. The server validates too — this is for
 *  immediate feedback, not trust. */
export const systemMenuSchema = yup.object({
  userAccessTypeId: yup.number().min(1, "Access type is required.").required(),
  menuName: yup.string().trim().required("Menu name is required.").max(50, "Menu name must be 50 characters or fewer."),
  menuPath: yup.string().trim().required("Menu path is required.").max(50, "Menu path must be 50 characters or fewer."),
  menuIcon: yup.string().trim().max(50, "Icon must be 50 characters or fewer.").nullable(),
  parentId: yup.number().nullable(),
  isParent: yup.boolean().nullable(),
  isSubParent: yup.boolean().nullable(),
  orderBy: yup.number().min(0, "Order must be zero or greater.").nullable(),
});

export type SystemMenuFormValues = yup.InferType<typeof systemMenuSchema>;

export const systemMenuDefaults: SystemMenuFormValues = {
  userAccessTypeId: 0,
  menuName: "",
  menuPath: "",
  menuIcon: "",
  parentId: null,
  isParent: false,
  isSubParent: false,
  orderBy: null,
};

export const userAccessSchema = yup.object({
  userId: yup.number().min(1, "User is required.").required(),
  userAccessId: yup.number().min(1, "Access type is required.").required(),
  isActive: yup.boolean().required(),
});

export type UserAccessFormValues = yup.InferType<typeof userAccessSchema>;

export const userAccessDefaults: UserAccessFormValues = {
  userId: 0,
  userAccessId: 0,
  isActive: true,
};

export const userAccessTypeSchema = yup.object({
  accessType: yup
    .string()
    .trim()
    .required("Name is required.")
    .max(50, "Name must be 50 characters or fewer."),
  isActive: yup.boolean().required(),
});

export type UserAccessTypeFormValues = yup.InferType<typeof userAccessTypeSchema>;

export const userAccessTypeDefaults: UserAccessTypeFormValues = {
  accessType: "",
  isActive: true,
};
