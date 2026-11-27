/**
 * The Weekly Check-in modal's values (BR-PIP-003, ruling R11): the four dates, one rich note per review objective
 * and, on create, the Manager / Team Leader signature. Also the discard guard's "is there unsaved work" test and
 * the server's `Notes.{objectiveId}` 400 keys mapped onto the note cards. Pure: no React.
 */
import { ApiError } from "@shared/api/httpClient";
import { isBlankRich } from "@features/pips/lib/issues";
import type {
  CreatePipCheckInRequest, PipCheckInDto, PipReviewObjectiveDto, UpdatePipCheckInRequest,
} from "@features/pips/types";

/** One objective's note card. `name` is the objective's name (snapshotted on an existing check-in). */
export interface CheckInNoteValue {
  objectiveId: number;
  name: string;
  notes: string;
}

export interface CheckInValues {
  checkInDate: string;
  weeklyCheckoutDate: string;
  evaluationStart: string;
  evaluationEnd: string;
  notes: CheckInNoteValue[];
  /** Create only; "" on edit (the manager's signature is not asked again). */
  managerSignature: string;
}

/**
 * A new check-in: empty dates, one empty card per ACTIVE objective, in the order `GET /form` sends them (the
 * server's display order, a missing one last; FR M2: not re-sorted here).
 *
 * @example
 * newCheckInValues([{ objectiveId: 1, name: "Attendance", displayOrder: 1 }, { objectiveId: 2, name: "Quality", displayOrder: null }]).notes
 * // → [{ objectiveId: 1, name: "Attendance", notes: "" }, { objectiveId: 2, name: "Quality", notes: "" }]
 */
export function newCheckInValues(objectives: readonly PipReviewObjectiveDto[]): CheckInValues {
  return {
    checkInDate: "", weeklyCheckoutDate: "", evaluationStart: "", evaluationEnd: "",
    notes: objectives.map((o) => ({ objectiveId: o.objectiveId, name: o.name, notes: "" })),
    managerSignature: "",
  };
}

/** An existing check-in: its dates and the objectives it RECORDED (a since-retired one stays, a new one is not added). */
export function checkInValuesFrom(checkIn: PipCheckInDto): CheckInValues {
  return {
    checkInDate: checkIn.checkInDate ?? "",
    weeklyCheckoutDate: checkIn.weeklyCheckoutDate ?? "",
    evaluationStart: checkIn.evaluationStart ?? "",
    evaluationEnd: checkIn.evaluationEnd ?? "",
    notes: checkIn.notes.map((n) => ({ objectiveId: n.objectiveId, name: n.objectiveName ?? `Objective ${n.objectiveId}`, notes: n.notes ?? "" })),
    managerSignature: "",
  };
}

const DATE_FIELDS = ["checkInDate", "weeklyCheckoutDate", "evaluationStart", "evaluationEnd"] as const;

/**
 * The discard guard (old modal `hasUnsavedWork`): on create, any date, the signature or any non-empty note is
 * work; on edit, any date or note that differs from the check-in as loaded (`baseline`).
 *
 * @example
 * hasUnsavedWork(newCheckInValues([]), null)                                  // → false
 * hasUnsavedWork({ ...newCheckInValues([]), checkInDate: "2026-12-01" }, null) // → true
 * hasUnsavedWork(baseline, baseline)                                          // → false
 */
export function hasUnsavedWork(values: CheckInValues, baseline: CheckInValues | null): boolean {
  if (baseline === null) {
    return DATE_FIELDS.some((f) => values[f] !== "") || values.managerSignature !== "" || values.notes.some((n) => !isBlankRich(n.notes));
  }
  if (DATE_FIELDS.some((f) => values[f] !== baseline[f])) return true;
  return values.notes.some((n) => {
    const before = baseline.notes.find((b) => b.objectiveId === n.objectiveId)?.notes ?? "";
    return n.notes !== before && !(isBlankRich(n.notes) && isBlankRich(before));
  });
}

/** The edit body: dates and one note per recorded objective. */
export function toUpdateCheckInRequest(values: CheckInValues): UpdatePipCheckInRequest {
  return {
    checkInDate: values.checkInDate,
    weeklyCheckoutDate: values.weeklyCheckoutDate,
    evaluationStart: values.evaluationStart,
    evaluationEnd: values.evaluationEnd,
    notes: values.notes.map((n) => ({ objectiveId: n.objectiveId, notes: n.notes })),
  };
}

/** The create body: the edit body plus the Manager / Team Leader signature. */
export function toCreateCheckInRequest(values: CheckInValues): CreatePipCheckInRequest {
  return { ...toUpdateCheckInRequest(values), managerSignature: values.managerSignature };
}

const NOTE_KEY = /^Notes\.(\d+)$/i;

/**
 * The server's `Notes.{objectiveId}` keys renamed to the card's field path (`notes.{index}.notes`). A key for an
 * objective not on the form (e.g. "missing": an objective added since the form loaded) and the bare `Notes` key
 * stay as they are, so `applyServerErrors` toasts them.
 *
 * @example
 * remapNoteErrors(new ApiError("…", 400, { "Notes.7": ["Notes are required"] }), [{ objectiveId: 7, … }]).errors
 * // → { "notes.0.notes": ["Notes are required"] }
 */
export function remapNoteErrors(error: unknown, notes: readonly CheckInNoteValue[]): unknown {
  if (!(error instanceof ApiError) || !error.isValidation) return error;
  const errors: Record<string, string[]> = {};
  for (const [key, messages] of Object.entries(error.errors ?? {})) {
    const match = NOTE_KEY.exec(key);
    const index = match ? notes.findIndex((n) => n.objectiveId === Number(match[1])) : -1;
    const renamed = index >= 0 ? `notes.${index}.notes` : key;
    errors[renamed] = [...(errors[renamed] ?? []), ...messages];
  }
  return new ApiError(error.message, error.status, errors);
}

/**
 * FR M4: the target of an "outside" pointer event lies in Sonner's toaster (`[data-sonner-toaster]`), which renders
 * outside the dialog; closing or clicking a toast must not ask to discard the check-in.
 *
 * @example
 * isInsideToaster(document.querySelector("[data-sonner-toaster] li")) // → true
 * isInsideToaster(document.body)                                       // → false
 */
export function isInsideToaster(target: EventTarget | null): boolean {
  return target instanceof Element && target.closest("[data-sonner-toaster]") !== null;
}

/** The form's fields a 400 can land on (the bare `notes` array is left out so its message is toasted). */
export function checkInFieldNames(notes: readonly CheckInNoteValue[]): string[] {
  return [...DATE_FIELDS, "managerSignature", ...notes.map((_, index) => `notes.${index}.notes`)];
}
