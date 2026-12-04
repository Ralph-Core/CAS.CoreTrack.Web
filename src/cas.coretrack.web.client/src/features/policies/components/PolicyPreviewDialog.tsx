import { IconDownload } from "@tabler/icons-react";
import { Button } from "@shared/components/ui/button";
import {
  Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle,
} from "@shared/components/ui/dialog";
import { PolicyFileView } from "@features/policies/components/PolicyFileView";
import { usePolicyDownload, type PolicyFileTarget } from "@features/policies/hooks/usePolicyDocuments";
import { usePolicyFile } from "@features/policies/queries";

interface PolicyPreviewDialogProps {
  /** What to show; `null` closes the dialog. */
  target: PolicyFileTarget | null;
  onClose: () => void;
}

/**
 * Preview Document / View Document (ruling R7): the stamped .docx rendered in the app, with Download. A manager's
 * preview is the document with the management signatures (their own copy when it is assigned to them: the server
 * answers /preview with the caller's copy); with an employee, that employee's acknowledged copy.
 */
export function PolicyPreviewDialog({ target, onClose }: PolicyPreviewDialogProps) {
  return (
    <Dialog open={target !== null} onOpenChange={(open) => !open && onClose()}>
      <DialogContent className="flex max-h-[95dvh] flex-col sm:max-w-5xl">
        {/* Inside the content, so the file is fetched only while open (Radix unmounts it when closed). */}
        {target ? <PreviewBody target={target} onClose={onClose} /> : null}
      </DialogContent>
    </Dialog>
  );
}

function PreviewBody({ target, onClose }: { target: PolicyFileTarget; onClose: () => void }) {
  const file = usePolicyFile(target.id, target.employeeId);
  const download = usePolicyDownload();
  return (
    <>
      <DialogHeader>
        <DialogTitle className="break-words">{target.documentName}</DialogTitle>
        <DialogDescription>
          {target.employeeId
            ? `${target.employeeName ?? "The employee"}'s acknowledged copy, with the signatures stamped in.`
            : "The document with the management signatures stamped in. If it is assigned to you, this is your own copy."}
        </DialogDescription>
      </DialogHeader>
      <PolicyFileView file={file} title={target.documentName} className="h-[65vh] min-h-72" />
      <DialogFooter>
        <Button type="button" variant="outline" onClick={onClose}>Close</Button>
        <Button type="button" disabled={!file.data} onClick={() => void download(target, file.data)}>
          <IconDownload aria-hidden />Download
        </Button>
      </DialogFooter>
    </>
  );
}
