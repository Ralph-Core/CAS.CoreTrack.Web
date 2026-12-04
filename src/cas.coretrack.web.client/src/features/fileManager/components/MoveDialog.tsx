import { useState } from "react";
import { IconFolder, IconFolders } from "@tabler/icons-react";
import { toast } from "sonner";
import { Button } from "@shared/components/ui/button";
import {
  Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle,
} from "@shared/components/ui/dialog";
import { cn } from "@shared/lib/cn";
import { apiErrorMessage } from "@shared/coretrack/lib/recordErrors";
import { ApiError } from "@shared/api/httpClient";
import { isStale, useFileManagerMutations, useInvalidateFileManager } from "@features/fileManager/queries";
import { moveTargets, type TreeNode } from "@features/fileManager/lib/tree";
import type { ItemRef } from "@features/fileManager/types";

interface MoveDialogProps {
  /** What is being moved; `null` closes the dialog. */
  item: ItemRef | null;
  roots: readonly TreeNode[];
  /** The folder the item is in now (`null` = top level). */
  currentFolderId: number | null;
  onClose: () => void;
}

/**
 * Move to Folder: a tree picker. The item itself and everything below it are disabled for a folder (the server
 * refuses that too, 409), and so is the folder it is already in.
 */
export function MoveDialog({ item, roots, currentFolderId, onClose }: MoveDialogProps) {
  return (
    <Dialog open={item !== null} onOpenChange={(open) => !open && onClose()}>
      <DialogContent className="sm:max-w-lg">
        {item ? <MoveBody item={item} roots={roots} currentFolderId={currentFolderId} onClose={onClose} /> : null}
      </DialogContent>
    </Dialog>
  );
}

function MoveBody({ item, roots, currentFolderId, onClose }: Omit<MoveDialogProps, "item"> & { item: ItemRef }) {
  const { move } = useFileManagerMutations();
  const invalidate = useInvalidateFileManager();
  const [target, setTarget] = useState<number | null | undefined>(undefined);
  const [error, setError] = useState<string | null>(null);
  const targets = moveTargets(roots, item, currentFolderId);

  async function submit() {
    if (target === undefined) return;
    setError(null);
    try {
      await move.mutateAsync({ item, targetFolderId: target });
      toast.success(item.kind === "folder" ? "Folder moved successfully." : "File moved successfully.");
      onClose();
    } catch (failure) {
      setError(apiErrorMessage(failure, "Could not move the item. Please try again."));
      if (failure instanceof ApiError && isStale(failure)) void invalidate();
    }
  }

  return (
    <>
      <DialogHeader>
        <DialogTitle>Move to Folder</DialogTitle>
        <DialogDescription className="break-words">Choose where to move &ldquo;{item.name}&rdquo;.</DialogDescription>
      </DialogHeader>
      <ul role="radiogroup" aria-label="Destination folder" className="max-h-72 space-y-0.5 overflow-auto rounded-md border p-1">
        {targets.map((t) => {
          const Icon = t.folderId === null ? IconFolders : IconFolder;
          const selected = target === t.folderId;
          return (
            <li key={t.folderId ?? "top"}>
              <button type="button" role="radio" aria-checked={selected} disabled={t.disabledReason !== null}
                title={t.disabledReason ?? undefined} onClick={() => setTarget(t.folderId)}
                style={{ paddingLeft: `${0.5 + t.depth * 0.9}rem` }}
                className={cn(
                  "flex w-full items-center gap-2 rounded-md py-1.5 pr-2 text-left text-sm outline-none hover:bg-muted focus-visible:ring-3 focus-visible:ring-ring/50",
                  "disabled:cursor-not-allowed disabled:opacity-50 disabled:hover:bg-transparent",
                  selected && "bg-primary/10 font-medium ring-1 ring-primary/40",
                )}>
                <Icon aria-hidden className="size-4 shrink-0 text-primary" />
                <span className="min-w-0 flex-1 break-words">{t.label}</span>
                {t.disabledReason ? <span className="shrink-0 text-xs text-muted-foreground">{t.disabledReason}</span> : null}
              </button>
            </li>
          );
        })}
      </ul>
      {error ? <p role="alert" className="text-sm text-destructive">{error}</p> : null}
      <DialogFooter>
        <Button type="button" variant="outline" onClick={onClose} disabled={move.isPending}>Cancel</Button>
        <Button type="button" onClick={() => void submit()} disabled={target === undefined || move.isPending}>
          {move.isPending ? "Moving…" : "Move"}
        </Button>
      </DialogFooter>
    </>
  );
}
