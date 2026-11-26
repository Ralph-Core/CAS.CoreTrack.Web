/**
 * The multipart bodies `CoachingController` binds (`[FromForm]`; names case-insensitive): the request's fields,
 * the ticks as `Ticks[i].CategoryId` / `Ticks[i].ItemId` / `Ticks[i].Specifics`, removed attachment ids as a
 * repeated `RemovedAttachmentIds` key and the PDFs as `files`. No date is ever sent (BR-CCH-003).
 */
import type { CoachingTickRequest, CreateCoachingInput, UpdateCoachingInput } from "@features/coaching/types";

function appendTicks(body: FormData, ticks: readonly CoachingTickRequest[]) {
  ticks.forEach((tick, index) => {
    body.append(`Ticks[${index}].CategoryId`, String(tick.categoryId));
    body.append(`Ticks[${index}].ItemId`, String(tick.itemId));
    if (tick.specifics != null) body.append(`Ticks[${index}].Specifics`, tick.specifics);
  });
}

function appendFiles(body: FormData, files: readonly File[]) {
  for (const file of files) body.append("files", file, file.name);
}

/**
 * `CreateCoachingRequest` + `files`. `DepartmentId` is left out when unknown (the server resolves it; 0 would be
 * refused).
 *
 * @example
 * toCreateFormData({ employeeId: 2001, departmentId: 19, ticks: [{ categoryId: 1, itemId: 5, specifics: "x" }], … })
 * // → EmployeeId=2001, DepartmentId=19, Ticks[0].CategoryId=1, Ticks[0].ItemId=5, Ticks[0].Specifics=x, PerfConcerns, …
 */
export function toCreateFormData(input: CreateCoachingInput): FormData {
  const body = new FormData();
  body.append("EmployeeId", String(input.employeeId));
  if (input.departmentId != null && input.departmentId > 0) body.append("DepartmentId", String(input.departmentId));
  appendTicks(body, input.ticks);
  body.append("PerfConcerns", input.perfConcerns);
  body.append("SupervisorNotes", input.supervisorNotes);
  body.append("SupervisorSignature", input.supervisorSignature);
  appendFiles(body, input.files);
  return body;
}

/** `UpdateCoachingRequest` + `files`. Employee, department and coaching date never change. */
export function toUpdateFormData(input: UpdateCoachingInput): FormData {
  const body = new FormData();
  appendTicks(body, input.ticks);
  body.append("PerfConcerns", input.perfConcerns);
  body.append("SupervisorNotes", input.supervisorNotes);
  for (const id of input.removedAttachmentIds) body.append("RemovedAttachmentIds", String(id));
  appendFiles(body, input.files);
  return body;
}
