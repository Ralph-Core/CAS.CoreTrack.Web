import { IconFileOff } from "@tabler/icons-react";
import type { UseQueryResult } from "@tanstack/react-query";
import type { ApiError, FileDownload } from "@shared/api/httpClient";
import { Skeleton } from "@shared/components/ui/skeleton";
import { cn } from "@shared/lib/cn";
import { apiErrorMessage } from "@shared/coretrack/lib/recordErrors";
import { DocxViewer } from "@features/policies/components/DocxViewer";

interface PolicyFileViewProps {
  /** `usePolicyFile(...)`: the stamped .docx. */
  file: UseQueryResult<FileDownload, ApiError>;
  title: string;
  /** Height of the viewer, e.g. "h-[70vh]". */
  className?: string;
}

/**
 * The stamped document in the viewer, or, in its place, why it is not shown: the server's message for a 409 (a
 * migrated document whose file is not copied yet, ruling R7; an employee who has not acknowledged) or any other
 * failure.
 */
export function PolicyFileView({ file, title, className }: PolicyFileViewProps) {
  if (file.isLoading) {
    return (
      <div role="status" aria-label="Loading the document" className={cn("space-y-3 rounded-lg border border-border p-6", className)}>
        <Skeleton className="mx-auto h-6 w-2/3" />
        <Skeleton className="mx-auto h-4 w-5/6" />
        <Skeleton className="mx-auto h-4 w-4/6" />
      </div>
    );
  }
  if (file.isError || !file.data) {
    return (
      <div role="alert" className={cn("flex flex-col items-center justify-center gap-2 rounded-lg border border-dashed border-border p-6 text-center", className)}>
        <IconFileOff aria-hidden className="size-8 text-muted-foreground" />
        <p className="max-w-md text-sm">{apiErrorMessage(file.error, "The document could not be loaded. Please try again.")}</p>
      </div>
    );
  }
  return <DocxViewer blob={file.data.blob} title={title} className={className} />;
}
