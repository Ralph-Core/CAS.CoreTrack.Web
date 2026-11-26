import { useState } from "react";
import { toast } from "sonner";
import { ApiError } from "@shared/api/httpClient";
import { saveBlob } from "@shared/coretrack/lib/download";
import { apiErrorMessage } from "@shared/coretrack/lib/recordErrors";
import { coachingApi } from "@features/coaching/api";
import { useInvalidateCoaching } from "@features/coaching/queries";
import type { CoachingAttachmentDto } from "@features/coaching/types";

/** The log a download is for (a table row or the detail record). */
export interface CoachingDocumentTarget {
  id: number;
  employeeName?: string | null;
}

/**
 * The "Download Coaching Document" dialog's state (ruling R12), shared by the row menu and the detail page:
 * `open(target)` shows the template choice for that log, `close()` hides it. The dialog itself is
 * `TemplateDownloadDialog`.
 */
export function useTemplateDownload() {
  const [target, setTarget] = useState<CoachingDocumentTarget | null>(null);
  return { target, open: (next: CoachingDocumentTarget) => setTarget(next), close: () => setTarget(null) };
}

export type TemplateDownload = ReturnType<typeof useTemplateDownload>;

/**
 * The log's downloads, each a Blob through the authenticated client (preview header included), saved under the
 * server's file name; both resolve after toasting and never reject:
 * - `pdf`: GET /{id}/pdf?templateId= (ruling R12; no templateId = the first active template, or the default layout when
 *   none is set up, FR I2); a 409 (template no longer active) refreshes the coaching data;
 * - `attachment`: GET /{id}/attachments/{attachmentId} (BR-CCH-003; the server checks the log's scope first).
 */
export function useCoachingDocuments() {
  const invalidate = useInvalidateCoaching();

  function refetchOnConflict(error: unknown) {
    if (error instanceof ApiError && (error.status === 409 || error.status === 404)) void invalidate();
  }

  async function pdf(target: CoachingDocumentTarget, templateId?: number): Promise<boolean> {
    const name = target.employeeName || "employee";
    const toastId = toast.loading(`Downloading ${name}'s coaching document...`);
    try {
      const { blob, fileName } = await coachingApi.downloadPdf(target.id, templateId);
      saveBlob(blob, fileName ?? `C-${target.id}-${name}.pdf`);
      toast.success("Coaching document downloaded successfully!", { id: toastId });
      return true;
    } catch (error) {
      toast.error(`Failed to download the coaching document. ${apiErrorMessage(error, "Please try again.")}`, { id: toastId });
      refetchOnConflict(error);
      return false;
    }
  }

  async function attachment(logId: number, file: CoachingAttachmentDto) {
    const toastId = toast.loading(`Downloading ${file.fileName}...`);
    try {
      const { blob, fileName } = await coachingApi.downloadAttachment(logId, file.attachmentId);
      saveBlob(blob, fileName ?? file.fileName);
      toast.success("Supporting document downloaded.", { id: toastId });
    } catch (error) {
      toast.error(`Failed to download ${file.fileName}. ${apiErrorMessage(error, "Please try again.")}`, { id: toastId });
      refetchOnConflict(error);
    }
  }

  return { pdf, attachment, refetchOnConflict };
}
