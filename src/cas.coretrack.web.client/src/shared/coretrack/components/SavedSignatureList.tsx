import { useId, useRef, useState } from "react";
import { IconTrash } from "@tabler/icons-react";
import { toast } from "sonner";
import { ConfirmDialog } from "@shared/components/common/ConfirmDialog";
import { Button } from "@shared/components/ui/button";
import { Skeleton } from "@shared/components/ui/skeleton";
import { cn } from "@shared/lib/cn";
import {
  MAX_SAVED_SIGNATURES, savedSignatureQueries, type SavedSignatureDto,
} from "@shared/coretrack/api/savedSignatures";
import { SELECTED_CLASS } from "@shared/coretrack/lib/pill";
import { formatDateTime, isPngDataUrl } from "@shared/coretrack/lib/recordView";
import { apiErrorMessage } from "@shared/coretrack/lib/recordErrors";

export interface SavedSignatureListProps {
  selectedId: number | null;
  onSelect: (signature: SavedSignatureDto | null) => void;
  /** Show the delete buttons (permission held and not read-only). */
  canDelete: boolean;
}

/** The Saved tab of SignatureDialog: my saved signatures (max 3) as radio tiles, each deletable. */
export function SavedSignatureList({ selectedId, onSelect, canDelete }: SavedSignatureListProps) {
  const name = useId();
  const list = savedSignatureQueries.useList();
  const remove = savedSignatureQueries.useRemove();
  const [deleting, setDeleting] = useState<SavedSignatureDto | null>(null);
  const listRef = useRef<HTMLDivElement>(null);
  const openerRef = useRef<HTMLButtonElement | null>(null);

  async function confirmDelete() {
    if (!deleting) return;
    try {
      await remove.mutateAsync(deleting.id);
      if (selectedId === deleting.id) onSelect(null);
      toast.success("Signature deleted.");
    } catch (error) {
      toast.error(apiErrorMessage(error, "Could not delete the signature. Please try again."));
    } finally {
      setDeleting(null);
    }
  }

  if (list.isPending) {
    return (
      <div className="grid gap-2" aria-busy="true" aria-label="Loading saved signatures">
        {[0, 1, 2].map((key) => <Skeleton key={key} className="h-20 rounded-lg" />)}
      </div>
    );
  }
  if (list.isError) {
    return (
      <div role="alert" className="space-y-2 rounded-lg border border-dashed p-4 text-center text-sm">
        <p className="text-muted-foreground">{apiErrorMessage(list.error, "Could not load your saved signatures.")}</p>
        <Button type="button" variant="outline" size="sm" onClick={() => void list.refetch()}>Try again</Button>
      </div>
    );
  }
  const saved = list.data;
  if (saved.length === 0) {
    return (
      <p className="rounded-lg border border-dashed p-4 text-center text-sm text-muted-foreground">
        You have no saved signatures yet. Draw one and choose “Save for later”.
      </p>
    );
  }

  return (
    <div className="space-y-2">
      <p className="text-xs text-muted-foreground">{saved.length} of {MAX_SAVED_SIGNATURES} saved</p>
      <div ref={listRef} role="radiogroup" aria-label="Saved signatures" className="grid gap-2">
        {saved.map((item, index) => (
          <div key={item.id} className="flex items-stretch gap-2">
            <label
              data-selected={selectedId === item.id || undefined}
              className={cn(
                "flex min-w-0 flex-1 cursor-pointer items-center gap-3 rounded-lg border border-border bg-background p-2 transition-colors hover:bg-muted has-focus-visible:ring-3 has-focus-visible:ring-ring/50",
                SELECTED_CLASS,
              )}
            >
              <input
                type="radio"
                name={name}
                className="sr-only"
                checked={selectedId === item.id}
                onChange={() => onSelect(item)}
              />
              <span className="flex h-16 min-w-0 flex-1 items-center justify-center rounded-md">
                {isPngDataUrl(item.signature) ? (
                  <img src={item.signature} alt={`Saved signature ${index + 1}`} className="max-h-full max-w-full object-contain dark:invert" />
                ) : (
                  <span className="text-xs text-muted-foreground">Image unavailable</span>
                )}
              </span>
              <span className="shrink-0 text-xs text-muted-foreground">
                Saved <time dateTime={item.createdAt}>{formatDateTime(item.createdAt)}</time>
              </span>
            </label>
            {canDelete ? (
              <Button
                type="button"
                variant="ghost"
                size="icon"
                className="self-center text-destructive"
                aria-label={`Delete saved signature ${index + 1}`}
                onClick={(event) => {
                  openerRef.current = event.currentTarget;
                  setDeleting(item);
                }}
              >
                <IconTrash aria-hidden />
              </Button>
            ) : null}
          </div>
        ))}
      </div>

      {/* BR-SIG-004: deletes always confirm first. */}
      <ConfirmDialog
        open={deleting !== null}
        title="Are you sure?"
        description="This saved signature will be removed and will no longer be available."
        confirmLabel="Yes, Delete it!"
        isPending={remove.isPending}
        onConfirm={() => void confirmDelete()}
        onCancel={() => !remove.isPending && setDeleting(null)}
        onCloseAutoFocus={(event) => {
          // Back to the delete button, or to the list when that signature is gone.
          event.preventDefault();
          const opener = openerRef.current;
          (opener?.isConnected ? opener : listRef.current?.querySelector("input"))?.focus();
        }}
      />
    </div>
  );
}
