import { IconAlertTriangle } from "@tabler/icons-react";
import { Button } from "@shared/components/ui/button";
import { apiErrorMessage } from "@shared/coretrack/lib/recordErrors";

/** A failed load (not a 404, which RecordBoundary turns into the not-found page): the reason and a retry. */
export function LoadError({ error, what, onRetry }: { error: unknown; what: string; onRetry: () => void }) {
  return (
    <div role="alert" className="flex flex-wrap items-center gap-3 rounded-lg border border-destructive/30 bg-destructive/5 px-4 py-3 text-sm">
      <IconAlertTriangle aria-hidden className="size-4 shrink-0 text-destructive" />
      <p className="min-w-0 flex-1">
        <span className="font-semibold">Could not load {what}.</span>{" "}
        <span className="text-muted-foreground">{apiErrorMessage(error, "Please try again.")}</span>
      </p>
      <Button type="button" variant="outline" size="sm" onClick={onRetry}>Try again</Button>
    </div>
  );
}
