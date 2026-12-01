import { IconRefresh } from "@tabler/icons-react";
import { Button } from "@shared/components/ui/button";

interface PickerLoadErrorProps {
  /** What failed to load, e.g. "the departments". */
  what: string;
  onRetry: () => void;
}

/** A picker list that failed to load: says so, with Retry, instead of looking like an empty list (5a M6). */
export function PickerLoadError({ what, onRetry }: PickerLoadErrorProps) {
  return (
    <div role="alert" className="flex flex-wrap items-center gap-2 p-2 text-sm text-destructive">
      <span>Could not load {what}.</span>
      <Button type="button" variant="outline" size="sm" onClick={onRetry}>
        <IconRefresh aria-hidden />Retry
      </Button>
    </div>
  );
}
