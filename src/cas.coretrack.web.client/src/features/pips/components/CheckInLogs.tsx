import { useId, useState } from "react";
import { IconEdit, IconPlus, IconSignature, IconTrash } from "@tabler/icons-react";
import { Button } from "@shared/components/ui/button";
import { ConfirmDialog } from "@shared/components/common/ConfirmDialog";
import { SignatureDialog } from "@shared/coretrack/components/SignatureDialog";
import { useIsReadOnlyView } from "@shared/coretrack/lib/readOnlyView";
import { CheckInCard } from "@features/pips/components/CheckInCard";
import { useDeleteCheckInAction, usePipSigning } from "@features/pips/hooks/usePipSigning";
import type { CheckInDialogState } from "@features/pips/hooks/useCheckInDialog";
import type { PipCheckInDto, PipDetailDto } from "@features/pips/types";

interface CheckInLogsProps {
  record: PipDetailDto;
  /**
   * `manage` (detail page): Add Weekly Check-in, and per log Edit / Delete; `sign` (acknowledgement page): per log
   * Sign. Every button follows the server's flags for this viewer (`canAddCheckIn`, and each log's `canEdit`,
   * `canDelete`, `canAcknowledge`); writes are hidden in a read-only view.
   */
  mode: "manage" | "sign";
  /** The check-in modal (manage mode). */
  dialog?: CheckInDialogState;
}

/** Weekly Check-in Logs (old View Detail accordion): oldest first, each with the actions this viewer may take. */
export function CheckInLogs({ record, mode, dialog }: CheckInLogsProps) {
  const readOnly = useIsReadOnlyView();
  const titleId = useId();
  const { signCheckIn } = usePipSigning(record);
  const remove = useDeleteCheckInAction(record.id);
  const [deleting, setDeleting] = useState<{ checkIn: PipCheckInDto; number: number } | null>(null);
  const [signing, setSigning] = useState<PipCheckInDto | null>(null);
  const canWrite = !readOnly;

  function actionsFor(checkIn: PipCheckInDto, number: number) {
    if (!canWrite) return null;
    if (mode === "sign") {
      return checkIn.canAcknowledge ? (
        <Button size="sm" onClick={() => setSigning(checkIn)}><IconSignature aria-hidden />Sign Check-in<span className="sr-only"> #{number}</span></Button>
      ) : null;
    }
    return (
      <>
        {checkIn.canEdit && dialog ? (
          <Button variant="outline" size="sm" onClick={() => dialog.openEdit(record, checkIn)}>
            <IconEdit aria-hidden />Edit<span className="sr-only"> Weekly Check-in #{number}</span>
          </Button>
        ) : null}
        {checkIn.canDelete ? (
          <Button variant="outline" size="sm" className="text-destructive" onClick={() => setDeleting({ checkIn, number })}>
            <IconTrash aria-hidden />Delete<span className="sr-only"> Weekly Check-in #{number}</span>
          </Button>
        ) : null}
      </>
    );
  }

  return (
    <section aria-labelledby={titleId} className="min-w-0 space-y-4 rounded-xl bg-card p-4 text-card-foreground ring-1 ring-foreground/10 sm:p-5">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h2 id={titleId} className="text-base font-semibold">Weekly Check-in Logs</h2>
        {mode === "manage" && canWrite && record.canAddCheckIn && dialog ? (
          <Button size="sm" onClick={() => dialog.openCreate(record)}><IconPlus aria-hidden />Add Weekly Check-in</Button>
        ) : null}
      </div>
      {record.checkIns.length === 0 ? <p className="text-sm text-muted-foreground">No weekly check-ins yet.</p> : null}
      {record.checkIns.map((checkIn, index) => (
        <CheckInCard
          key={checkIn.checkInId} checkIn={checkIn} number={index + 1} employeeName={record.employeeName}
          actions={actionsFor(checkIn, index + 1)}
        />
      ))}

      <ConfirmDialog
        open={deleting !== null}
        title="Delete Weekly Check-in?"
        description={`Weekly Check-in #${deleting?.number ?? ""} for ${record.employeeName ?? "this employee"} will be removed and will no longer be available.`}
        confirmLabel="Yes, Delete it!"
        isPending={remove.isDeleting}
        onConfirm={() => void (deleting ? remove.run(deleting.checkIn).then(() => setDeleting(null)) : undefined)}
        onCancel={() => !remove.isDeleting && setDeleting(null)}
      />
      <SignatureDialog
        open={signing !== null}
        onOpenChange={(open) => !open && setSigning(null)}
        title="Sign this weekly check-in"
        description="Your signature acknowledges this check-in. Once signed, it is locked."
        confirmLabel="Sign Check-in"
        onSign={async (dataUrl) => {
          if (signing) await signCheckIn(signing, dataUrl);
        }}
      />
    </section>
  );
}
