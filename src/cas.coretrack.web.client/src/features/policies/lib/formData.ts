/**
 * The multipart body `PoliciesController.Create` binds (`[FromForm] CreatePolicyRequest` + `IFormFile file`; names
 * case-insensitive): `DocumentName`, each id as a repeated key, and the .docx in `file`. Pure.
 */
import type { CreatePolicyInput } from "@features/policies/types";

function appendIds(body: FormData, key: string, ids: readonly number[] | undefined) {
  for (const id of ids ?? []) body.append(key, String(id));
}

/**
 * @example
 * toCreateFormData({ documentName: "Code of Conduct", departmentIds: [19, 7], managementRoleIds: [1], file })
 * // → DocumentName=Code of Conduct, DepartmentIds=19, DepartmentIds=7, ManagementRoleIds=1, file=<the .docx>
 */
export function toCreateFormData(input: CreatePolicyInput): FormData {
  const body = new FormData();
  body.append("DocumentName", input.documentName);
  appendIds(body, "DepartmentIds", input.departmentIds);
  appendIds(body, "BusinessUnitIds", input.businessUnitIds);
  appendIds(body, "EmployeeIds", input.employeeIds);
  appendIds(body, "ManagementRoleIds", input.managementRoleIds);
  body.append("file", input.file, input.file.name);
  return body;
}
