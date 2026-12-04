import { useEffect, useMemo } from "react";
import { IconDownload, IconFileOff } from "@tabler/icons-react";
import { Button } from "@shared/components/ui/button";
import {
  Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle,
} from "@shared/components/ui/dialog";
import { Skeleton } from "@shared/components/ui/skeleton";
import { apiErrorMessage } from "@shared/coretrack/lib/recordErrors";
import { isStale, useInvalidateListings, useViewFile } from "@features/fileManager/queries";
import { frameSandbox, inlineViewOf, viewerBlob } from "@features/fileManager/lib/viewer";
import { useFileDownload } from "@features/fileManager/hooks/useItemActions";
import type { FileItemDto } from "@features/fileManager/types";

/**
 * View (BR-FMG-004, ruling R15): fetches the bytes through the authenticated client and shows them from a blob URL
 * in a frame (text sandboxed; see `frameSandbox` for the PDF exception) or an image. The blob is retyped from the file's extension, the text frame has an empty
 * `sandbox` (no scripts, no same-origin) and the app window never navigates to the file. Anything else downloads.
 */
export function ViewerDialog({ file, onClose }: { file: FileItemDto | null; onClose: () => void }) {
  return (
    <Dialog open={file !== null} onOpenChange={(open) => !open && onClose()}>
      <DialogContent className="flex max-h-[95dvh] flex-col sm:max-w-5xl">
        {file ? <ViewerBody file={file} onClose={onClose} /> : null}
      </DialogContent>
    </Dialog>
  );
}

function ViewerBody({ file, onClose }: { file: FileItemDto; onClose: () => void }) {
  const query = useViewFile(file.fileId, true);
  const download = useFileDownload();
  const invalidateListings = useInvalidateListings();
  // 5b M4: a file trashed, purged or gone meanwhile (404 / 409) also refreshes the listing behind the dialog.
  useEffect(() => {
    if (isStale(query.error)) void invalidateListings();
  }, [query.error, invalidateListings]);
  const view = inlineViewOf(file.extension);
  const url = useMemo(() => {
    const blob = query.data ? viewerBlob(query.data.blob, file.extension) : null;
    return blob ? URL.createObjectURL(blob) : null;
  }, [query.data, file.extension]);
  useEffect(() => () => { if (url) URL.revokeObjectURL(url); }, [url]);

  return (
    <>
      <DialogHeader>
        <DialogTitle className="break-words">{file.fileName}</DialogTitle>
        <DialogDescription>Preview of the stored file.</DialogDescription>
      </DialogHeader>
      <div className="min-h-72 flex-1 overflow-auto rounded-lg border bg-muted/30">
        {query.isLoading ? (
          <div role="status" aria-label="Loading the file" className="space-y-3 p-6">
            <Skeleton className="mx-auto h-6 w-2/3" /><Skeleton className="mx-auto h-4 w-5/6" />
          </div>
        ) : query.isError || !url || !view ? (
          <div role="alert" className="flex h-full min-h-72 flex-col items-center justify-center gap-2 p-6 text-center">
            <IconFileOff aria-hidden className="size-8 text-muted-foreground" />
            <p className="max-w-md text-sm">{query.isError ? apiErrorMessage(query.error, "The file could not be loaded.") : "This file type cannot be shown here. Download it instead."}</p>
          </div>
        ) : view === "image" ? (
          <img src={url} alt={file.fileName} className="mx-auto max-h-[65vh] max-w-full object-contain" />
        ) : (
          <iframe src={url} sandbox={frameSandbox(file.extension)} referrerPolicy="no-referrer" title={file.fileName} className="h-[65vh] w-full bg-background" />
        )}
      </div>
      <DialogFooter>
        <Button type="button" variant="outline" onClick={onClose}>Close</Button>
        <Button type="button" onClick={() => void download(file)}><IconDownload aria-hidden />Download</Button>
      </DialogFooter>
    </>
  );
}
