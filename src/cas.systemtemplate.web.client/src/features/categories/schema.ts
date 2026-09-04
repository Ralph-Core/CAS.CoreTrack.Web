import * as yup from "yup";

/** Mirrors CreateCategoryRequestValidator / UpdateCategoryRequestValidator on the server.
 *  The server validates too — this is for immediate feedback, not trust. */
export const categorySchema = yup.object({
  name: yup.string().trim().required("Name is required.").max(150, "Name must be 150 characters or fewer."),
  description: yup.string().trim().max(500, "Description must be 500 characters or fewer.").nullable(),
  isActive: yup.boolean().required(),
});

export type CategoryFormValues = yup.InferType<typeof categorySchema>;

export const categoryDefaults: CategoryFormValues = {
  name: "",
  description: "",
  isActive: true,
};
