import type { ReactNode } from "react";
import { IconFileTypePdf, IconX } from "@tabler/icons-react";
import { useWatch, type UseFormReturn } from "react-hook-form";
import { Button } from "@shared/components/ui/button";
import { FileDropzone } from "@shared/coretrack/components/FileDropzone";
import { formatBytes } from "@shared/coretrack/lib/filePurposes";
import { MAX_ATTACHMENTS } from "@features/coaching/lib/richFields";
import type { CoachingContentValues } from "@features/coaching/schema";

interface AttachmentFieldsProps {
  form: UseFormReturn<CoachingContentValues>;
  /** The log's saved attachments on the edit page (listed above the new ones). */
  existing?: ReactNode;
  disabled?: boolean;
}

/**
 * Supporting Documents (BR-CCH-003): PDFs only, up to 10 MB each and 5 per log (the dropzone checks type and
 * size; the form checks the count; the server checks all three again, and the content). Chosen files are listed
 * with Remove and travel with the save.
 */
export function AttachmentFields({ form, existing, disabled = false }: AttachmentFieldsProps) {
  const files = useWatch({ control: form.control, name: "files" });
  const error = form.formState.errors.files?.message;

  function setFiles(next: File[]) {
    // Validated at once, so the 5-file cap shows as soon as it is passed.
    form.setValue("files", next, { shouldDirty: true, shouldValidate: true });
  }

  return (
    <div className="min-w-0 space-y-3">
      {existing}
      <FileDropzone
        purpose="CoachingAttachment"
        multiple
        label="Upload Supporting Documents (PDF only)"
        hint={`at most ${MAX_ATTACHMENTS} per log`}
        onFiles={(added) => setFiles([...files, ...added])}
        disabled={disabled}
        error={error}
      />
      {files.length > 0 ? (
        <ul aria-label="Files to upload" className="space-y-2">
          {files.map((file, index) => (
            <li key={`${file.name}-${index}`} className="flex items-center gap-3 rounded-lg border border-border px-3 py-2 text-sm">
              <IconFileTypePdf aria-hidden className="size-5 shrink-0 text-muted-foreground" />
              <span className="min-w-0 flex-1 truncate" title={file.name}>{file.name}</span>
              <span className="shrink-0 text-xs text-muted-foreground">{formatBytes(file.size)}</span>
              <Button
                type="button" variant="ghost" size="icon-sm" disabled={disabled}
                aria-label={`Remove ${file.name}`} onClick={() => setFiles(files.filter((_, i) => i !== index))}
              >
                <IconX aria-hidden />
              </Button>
            </li>
          ))}
        </ul>
      ) : null}
    </div>
  );
}
