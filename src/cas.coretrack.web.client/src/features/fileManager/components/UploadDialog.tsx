import { useState } from "react";
import { IconFile, IconX } from "@tabler/icons-react";
import { toast } from "sonner";
import { Button } from "@shared/components/ui/button";
import {
  Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle,
} from "@shared/components/ui/dialog";
import { ApiError } from "@shared/api/httpClient";
import { FileDropzone } from "@shared/coretrack/components/FileDropzone";
import { formatBytes } from "@shared/coretrack/lib/filePurposes";
import { isStale, useAllowedTypes, useFileManagerMutations, useInvalidateFileManager } from "@features/fileManager/queries";
import { MAX_FILES_PER_UPLOAD } from "@features/fileManager/lib/rules";
import {
  acceptedExtensions, addToSelection, largestLimit, splitUploadErrors, typeLimitLines, type UploadErrors,
} from "@features/fileManager/lib/upload";

interface UploadDialogProps {
  open: boolean;
  /** Where the files go (`null` = top level). */
  folderId: number | null;
  onClose: () => void;
}

/**
 * Upload Files (ruling R14): the dropzone accepts exactly what `GET /allowed-types` returns, each type with its own
 * size limit, up to five files a request. The upload is all or nothing: a refusal lists the reason under the file it
 * concerns (the 400's `files[i]` keys) and nothing is stored.
 */
export function UploadDialog({ open, folderId, onClose }: UploadDialogProps) {
  return (
    <Dialog open={open} onOpenChange={(next) => !next && onClose()}>
      <DialogContent className="max-h-[95dvh] overflow-y-auto sm:max-w-xl">
        {open ? <UploadBody folderId={folderId} onClose={onClose} /> : null}
      </DialogContent>
    </Dialog>
  );
}

function UploadBody({ folderId, onClose }: Omit<UploadDialogProps, "open">) {
  const types = useAllowedTypes(true);
  const { upload } = useFileManagerMutations();
  const invalidate = useInvalidateFileManager();
  const [files, setFiles] = useState<File[]>([]);
  const [notes, setNotes] = useState<string[]>([]);
  const [errors, setErrors] = useState<UploadErrors>({ byIndex: new Map(), general: [] });
  const allowed = types.data ?? [];

  function choose(incoming: File[]) {
    const next = addToSelection(files, incoming, allowed);
    setFiles(next.files);
    setNotes(next.notes);
    setErrors({ byIndex: new Map(), general: [] });
  }

  async function submit() {
    setErrors({ byIndex: new Map(), general: [] });
    try {
      const saved = await upload.mutateAsync({ folderId, files });
      toast.success(`${saved.length} file(s) uploaded successfully.`);
      onClose();
    } catch (error) {
      if (error instanceof ApiError && error.isValidation) setErrors(splitUploadErrors(error.errors));
      else if (error instanceof ApiError) {
        setErrors({ byIndex: new Map(), general: [error.message] });
        if (isStale(error)) void invalidate();
      } else setErrors({ byIndex: new Map(), general: ["The upload failed. Please try again."] });
    }
  }

  return (
    <>
      <DialogHeader>
        <DialogTitle>Upload Files</DialogTitle>
        <DialogDescription>
          Up to {MAX_FILES_PER_UPLOAD} files at a time. If any file is refused, none are uploaded.
        </DialogDescription>
      </DialogHeader>

      {types.isError ? (
        <p role="alert" className="text-sm text-destructive">{types.error.message}</p>
      ) : (
        <FileDropzone purpose="FileManager" label="Files" multiple accept={acceptedExtensions(allowed)}
          maxBytes={largestLimit(allowed) || undefined} onFiles={choose} disabled={types.isLoading || upload.isPending} />
      )}
      {allowed.length > 0 ? (
        <details className="text-xs text-muted-foreground">
          <summary className="cursor-pointer">Allowed types and size limits</summary>
          <p className="mt-1 break-words">{typeLimitLines(allowed).join(" · ")}</p>
        </details>
      ) : null}

      {notes.length > 0 ? (
        <ul role="status" className="space-y-0.5 text-sm text-amber-700 dark:text-amber-400">
          {notes.map((note) => <li key={note}>{note}</li>)}
        </ul>
      ) : null}

      {files.length > 0 ? (
        <ul aria-label="Files to upload" className="divide-y rounded-md border">
          {files.map((file, index) => {
            const problem = errors.byIndex.get(index);
            return (
              <li key={file.name} className="flex items-start gap-2 px-3 py-2 text-sm">
                <IconFile aria-hidden className="mt-0.5 size-4 shrink-0 text-muted-foreground" />
                <div className="min-w-0 flex-1">
                  <p className="break-words font-medium">{file.name} <span className="font-normal text-muted-foreground">({formatBytes(file.size)})</span></p>
                  {problem ? <p role="alert" className="text-destructive">{problem}</p> : null}
                </div>
                <Button type="button" variant="ghost" size="icon-sm" aria-label={`Remove ${file.name}`} disabled={upload.isPending}
                  onClick={() => { setFiles(files.filter((f) => f !== file)); setErrors({ byIndex: new Map(), general: [] }); }}>
                  <IconX aria-hidden />
                </Button>
              </li>
            );
          })}
        </ul>
      ) : null}
      {errors.general.length > 0 ? (
        <ul role="alert" className="space-y-0.5 text-sm text-destructive">
          {errors.general.map((message) => <li key={message}>{message}</li>)}
        </ul>
      ) : null}

      <DialogFooter>
        <Button type="button" variant="outline" onClick={onClose} disabled={upload.isPending}>Cancel</Button>
        <Button type="button" onClick={() => void submit()} disabled={files.length === 0 || upload.isPending}>
          {upload.isPending ? "Uploading…" : "Upload"}
        </Button>
      </DialogFooter>
    </>
  );
}
