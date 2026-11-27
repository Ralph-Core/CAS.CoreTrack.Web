import { useState } from "react";
import type { PipCheckInDto, PipDetailDto, PipListItemDto } from "@features/pips/types";

/** What the Weekly Check-in modal is open for: a new check-in on a PIP, or one of its check-ins to edit. */
export interface CheckInTarget {
  pipId: number;
  employeeName?: string | null;
  /** The PIP's date (its save date), shown in the modal's Employee Information. */
  pipDate: string;
  /** Present when editing. */
  checkIn?: PipCheckInDto;
}

const pipOf = (pip: PipDetailDto | PipListItemDto) => ({
  pipId: pip.id,
  employeeName: pip.employeeName,
  pipDate: "reportDate" in pip ? pip.reportDate : pip.createdAt,
});

/**
 * The Weekly Check-in modal's state, shared by the dashboard's row menu and the detail page: `openCreate(pip)`
 * opens a new check-in on that PIP, `openEdit(pip, checkIn)` opens one to edit, `close()` hides it (the modal
 * itself asks before discarding work).
 */
export function useCheckInDialog() {
  const [target, setTarget] = useState<CheckInTarget | null>(null);
  return {
    target,
    openCreate: (pip: PipDetailDto | PipListItemDto) => setTarget(pipOf(pip)),
    openEdit: (pip: PipDetailDto, checkIn: PipCheckInDto) => setTarget({ ...pipOf(pip), checkIn }),
    close: () => setTarget(null),
  };
}

export type CheckInDialogState = ReturnType<typeof useCheckInDialog>;
