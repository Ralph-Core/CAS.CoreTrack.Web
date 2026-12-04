import * as yup from "yup";
import { nameError } from "@features/fileManager/lib/names";

/** Mirrors the server's name rules (`FileManagerRules.NameError`, with its texts). */
export const nameSchema = yup.object({
  name: yup.string().default("").test("name", (value, context) => {
    const problem = nameError(value ?? "");
    return problem ? context.createError({ message: problem }) : true;
  }),
});

export type NameFormValues = yup.InferType<typeof nameSchema>;
