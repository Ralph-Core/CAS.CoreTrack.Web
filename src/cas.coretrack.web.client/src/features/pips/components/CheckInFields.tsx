import type { ReactNode } from "react";
import { Controller } from "react-hook-form";
import { useAuth } from "@app/providers/AuthProvider";
import { RichTextField } from "@shared/coretrack/components/RichTextField";
import { isPngDataUrl } from "@shared/coretrack/lib/recordView";
import { SignatureField } from "@features/scorecards/components/SignatureField";
import { longDate } from "@features/scorecards/lib/format";
import { DateField } from "@features/pips/components/DateField";
import { NOTE_MESSAGES, PIP_RICH_FEATURES, PIP_RICH_LIMITS } from "@features/pips/lib/messages";
import { checkInSignatures } from "@features/pips/lib/recordView";
import type { CheckInForm } from "@features/pips/hooks/useCheckInForm";
import type { CheckInTarget } from "@features/pips/hooks/useCheckInDialog";

function Group({ title, children }: { title: string; children: ReactNode }) {
  return (
    <fieldset className="min-w-0 space-y-3">
      <legend className="mb-3 text-sm font-semibold">{title}</legend>
      {children}
    </fieldset>
  );
}

/**
 * The modal's sections (old WeeklyCheckinLogModal.jsx): Employee Information (read-only), Check-in Period (four
 * required dates), one required rich note per review objective, and the Manager / Team Leader signature (drawn on
 * create, shown read-only on edit).
 */
export function CheckInFields({ target, checkIn }: { target: CheckInTarget; checkIn: CheckInForm }) {
  const { user } = useAuth();
  const { form, editing, isSaving } = checkIn;
  const { errors } = form.formState;
  const notes = checkIn.objectives;
  const date = (name: "checkInDate" | "weeklyCheckoutDate" | "evaluationStart" | "evaluationEnd", label: string) => (
    <DateField label={label} required disabled={isSaving} registration={form.register(name)} error={errors[name]?.message} />
  );
  const manager = target.checkIn ? checkInSignatures(target.checkIn)[0] : null;

  return (
    <div className="min-w-0 space-y-6">
      <Group title="Employee Information">
        <dl className="grid gap-x-6 gap-y-2 sm:grid-cols-2">
          <div><dt className="text-sm text-muted-foreground">Employee</dt><dd className="text-sm font-semibold">{target.employeeName || "—"}</dd></div>
          <div><dt className="text-sm text-muted-foreground">PIP Date</dt><dd className="text-sm font-semibold">{longDate(target.pipDate)}</dd></div>
        </dl>
      </Group>
      <Group title="Check-in Period">
        <div className="grid gap-4 sm:grid-cols-2">
          {date("checkInDate", "Check-In Date")}
          {date("weeklyCheckoutDate", "Weekly Check-out Date")}
          {date("evaluationStart", "Evaluation Period Start")}
          {date("evaluationEnd", "Evaluation Period End")}
        </div>
      </Group>
      <Group title="Review Objectives">
        {notes.map((note, index) => (
          <Controller
            key={note.objectiveId}
            control={form.control}
            name={`notes.${index}.notes`}
            render={({ field, fieldState }) => (
              <RichTextField
                label={`${index + 1}. ${note.name}`} required placeholder="Enter the notes for this objective..." minHeight="6rem"
                value={field.value ?? ""} onChange={field.onChange} onBlur={field.onBlur} ref={field.ref}
                error={fieldState.error?.message} readOnly={isSaving}
                features={PIP_RICH_FEATURES} limits={PIP_RICH_LIMITS} imageMessages={NOTE_MESSAGES.images}
                ignoreLoadChanges={editing}
              />
            )}
          />
        ))}
        {notes.length === 0 ? <p className="text-sm text-muted-foreground">No review objectives are set up.</p> : null}
      </Group>
      <Group title="Signature">
        {editing ? (
          <div className="space-y-1.5">
            <p className="text-sm text-muted-foreground">The Manager / Team Leader signature stays as saved.</p>
            <div className="flex h-24 items-center justify-center rounded-lg border border-dashed border-border bg-background">
              {isPngDataUrl(manager?.imageDataUrl) ? (
                <img src={manager.imageDataUrl} alt={`Manager / Team Leader signature${manager.signerName ? ` of ${manager.signerName}` : ""}`} className="max-h-full max-w-full object-contain dark:invert" />
              ) : <span className="text-sm text-muted-foreground">Not signed</span>}
            </div>
            {manager?.signerName ? <p className="text-sm font-semibold">{manager.signerName}</p> : null}
          </div>
        ) : (
          <Controller
            control={form.control}
            name="managerSignature"
            render={({ field, fieldState }) => (
              <SignatureField
                label="Manager / Team Leader Signature" value={field.value} onChange={field.onChange} error={fieldState.error?.message}
                signerName={user?.fullName} signerCaption="Manager / Team Leader" disabled={isSaving}
              />
            )}
          />
        )}
      </Group>
    </div>
  );
}
