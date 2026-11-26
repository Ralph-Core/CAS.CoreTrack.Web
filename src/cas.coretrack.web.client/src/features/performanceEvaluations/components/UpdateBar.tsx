import { Button } from "@shared/components/ui/button";
import type { EvaluationEdit } from "@features/performanceEvaluations/hooks/useEvaluationEditForm";

/**
 * The prototype's "Update Scorecard" bar (wording kept verbatim, as the old View page's button): shown
 * only while the editable evaluation has unsaved changes, kept in view at the bottom of the page.
 */
export function UpdateBar({ edit }: { edit: EvaluationEdit }) {
  if (!edit.isDirty) return null;
  return (
    <section
      aria-label="Unsaved changes"
      className="sticky bottom-4 z-10 flex flex-wrap items-center justify-between gap-3 rounded-xl bg-card px-4 py-3 text-card-foreground shadow-lg ring-1 ring-foreground/10"
    >
      <p className="text-sm">
        <span className="font-semibold">You have unsaved changes.</span>{" "}
        <span className="text-muted-foreground">The score is re-checked and saved by the server.</span>
      </p>
      <div className="flex gap-2">
        <Button type="button" variant="outline" onClick={edit.cancel} disabled={edit.isSaving}>Cancel</Button>
        <Button type="button" onClick={() => void edit.save()} disabled={edit.isSaving}>
          {edit.isSaving ? "Updating..." : "Update Scorecard"}
        </Button>
      </div>
    </section>
  );
}
