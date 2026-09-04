import * as yup from "yup";
import { ItemStatus, type ItemStatusValue } from "@features/items/types";

/** Mirrors CreateItemRequestValidator / UpdateItemRequestValidator on the server. */
export const itemSchema = yup.object({
  name: yup.string().trim().required("Name is required.").max(200, "Name must be 200 characters or fewer."),
  description: yup.string().trim().max(1000, "Description must be 1000 characters or fewer.").nullable(),
  categoryId: yup.number().typeError("Select a category.").min(1, "Select a category.").required(),
  unitPrice: yup.number().typeError("Unit price must be a number.").min(0, "Unit price cannot be negative.").required(),
  quantity: yup.number().typeError("Quantity must be a number.").min(0, "Quantity cannot be negative.").required(),
  status: yup
    .number<ItemStatusValue>()
    .oneOf([ItemStatus.Draft, ItemStatus.Active, ItemStatus.Discontinued], "Select a status.")
    .required(),
  isActive: yup.boolean().required(),
});

export type ItemFormValues = yup.InferType<typeof itemSchema>;

export const itemDefaults: ItemFormValues = {
  name: "",
  description: "",
  categoryId: 0,
  unitPrice: 0,
  quantity: 0,
  status: ItemStatus.Draft,
  isActive: true,
};
