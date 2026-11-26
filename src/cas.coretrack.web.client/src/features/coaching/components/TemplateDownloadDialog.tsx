import { useId, useState } from "react";
import { IconDownload } from "@tabler/icons-react";
import { Button } from "@shared/components/ui/button";
import {
  Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle,
} from "@shared/components/ui/dialog";
import { Label } from "@shared/components/ui/label";
import {
  Select, SelectContent, SelectItem, SelectTrigger, SelectValue,
} from "@shared/components/ui/select";
import { apiErrorMessage } from "@shared/coretrack/lib/recordErrors";
import { useCoachingDocuments, type CoachingDocumentTarget, type TemplateDownload } from "@features/coaching/hooks/useCoachingDocuments";
import { useCoachingTemplates } from "@features/coaching/queries";

/**
 * "Download Coaching Document" (old dashboard dialog, ruling R12): choose one of the active templates
 * (GET /templates), then Download renders the log with it (GET /{id}/pdf?templateId=). The first template is
 * chosen to start with. With no template set up, Download renders the default layout (no templateId; FR I2,
 * BR-SIG-009). The dialog closes after a successful download.
 */
export function TemplateDownloadDialog({ download }: { download: TemplateDownload }) {
  const { target, close } = download;
  return (
    <Dialog open={target !== null} onOpenChange={(open) => !open && close()}>
      <DialogContent className="sm:max-w-md">
        <DialogHeader>
          <DialogTitle>Download Coaching Document</DialogTitle>
          <DialogDescription>Select a template to download the coaching document.</DialogDescription>
        </DialogHeader>
        {/* Keyed by log: a new target starts from the first template again. */}
        {target ? <TemplateChoice key={target.id} target={target} onDone={close} /> : null}
      </DialogContent>
    </Dialog>
  );
}

function TemplateChoice({ target, onDone }: { target: CoachingDocumentTarget; onDone: () => void }) {
  const templates = useCoachingTemplates();
  const documents = useCoachingDocuments();
  const [chosen, setChosen] = useState<string>("");
  const [busy, setBusy] = useState(false);
  const selectId = useId();
  const list = templates.data ?? [];
  const value = chosen || (list[0] ? String(list[0].templateId) : "");
  /** Loaded, and nothing to choose from: the server renders its default layout. */
  const noTemplates = templates.isSuccess && list.length === 0;
  const canDownload = !busy && (value !== "" || noTemplates);

  async function run() {
    if (!canDownload) return;
    setBusy(true);
    const ok = await documents.pdf(target, value ? Number(value) : undefined);
    setBusy(false);
    if (ok) onDone();
  }

  return (
    <>
      <div className="space-y-1.5">
        <Label htmlFor={selectId}>Template</Label>
        <Select value={value} onValueChange={setChosen} disabled={templates.isLoading || list.length === 0 || busy}>
          <SelectTrigger id={selectId} className="w-full">
            <SelectValue placeholder={templates.isLoading ? "Loading templates..." : noTemplates ? "Standard layout" : "Select a template"} />
          </SelectTrigger>
          <SelectContent>
            {list.map((template) => (
              <SelectItem key={template.templateId} value={String(template.templateId)}>{template.name}</SelectItem>
            ))}
          </SelectContent>
        </Select>
        {templates.isError ? (
          <p role="alert" className="text-sm text-destructive">{apiErrorMessage(templates.error, "Could not load the templates.")}</p>
        ) : noTemplates ? (
          <p role="status" className="text-sm text-muted-foreground">
            No coaching template is set up yet. The document downloads in the standard layout.
          </p>
        ) : null}
      </div>
      <DialogFooter>
        <Button type="button" variant="outline" onClick={onDone} disabled={busy}>Cancel</Button>
        <Button type="button" onClick={() => void run()} disabled={!canDownload}>
          <IconDownload aria-hidden />
          {busy ? "Downloading..." : "Download"}
        </Button>
      </DialogFooter>
    </>
  );
}
