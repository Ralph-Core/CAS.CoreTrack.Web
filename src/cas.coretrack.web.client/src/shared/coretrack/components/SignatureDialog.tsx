import { useState, type ReactNode } from "react";
import { IconDeviceFloppy } from "@tabler/icons-react";
import { Tabs as TabsPrimitive } from "radix-ui";
import { toast } from "sonner";
import { Button } from "@shared/components/ui/button";
import {
  Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle,
} from "@shared/components/ui/dialog";
import { usePermission } from "@shared/hooks/usePermission";
import { cn } from "@shared/lib/cn";
import {
  SAVED_SIGNATURE_PERMISSIONS, savedSignatureQueries, type SavedSignatureDto,
} from "@shared/coretrack/api/savedSignatures";
import { PILL_CLASS, SELECTED_CLASS } from "@shared/coretrack/lib/pill";
import { useIsReadOnlyView } from "@shared/coretrack/lib/readOnlyView";
import { apiErrorMessage } from "@shared/coretrack/lib/recordErrors";
import { SavedSignatureList } from "@shared/coretrack/components/SavedSignatureList";
import { SignHerePad } from "@shared/coretrack/components/SignHerePad";

export interface SignatureDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  /**
   * Receives the chosen D5 PNG data URL. The PAGE calls its module's sign endpoint here; this
   * dialog never does. Resolve to close the dialog; reject (e.g. let the ApiError through) to
   * keep it open, and its message is toasted.
   */
  onSign: (dataUrl: string) => void | Promise<unknown>;
  /** Default "Add your signature". */
  title?: string;
  description?: ReactNode;
  /** Default "Use this signature". */
  confirmLabel?: string;
  /**
   * Force read-only: no saving or deleting saved signatures. Previews and HR view-only are
   * read-only automatically (useIsReadOnlyView); this can only add read-only, never remove it.
   */
  readOnly?: boolean;
}

type Tab = "draw" | "saved";

/** Sign with a freshly drawn signature or one of my saved ones (max 3). Draw | Saved tabs. */
export function SignatureDialog({ open, onOpenChange, ...rest }: SignatureDialogProps) {
  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="sm:max-w-lg">
        {/* Inside the content, so every opening starts fresh (Radix unmounts it when closed). */}
        <SignatureDialogBody onClose={() => onOpenChange(false)} {...rest} />
      </DialogContent>
    </Dialog>
  );
}

function SignatureDialogBody({
  onClose, onSign, title = "Add your signature", description, confirmLabel = "Use this signature", readOnly = false,
}: Omit<SignatureDialogProps, "open" | "onOpenChange"> & { onClose: () => void }) {
  const { has } = usePermission();
  const readOnlyView = useIsReadOnlyView();
  const locked = readOnly || readOnlyView;
  const canView = has(SAVED_SIGNATURE_PERMISSIONS.view);
  const canSave = has(SAVED_SIGNATURE_PERMISSIONS.create) && !locked;
  const canDelete = has(SAVED_SIGNATURE_PERMISSIONS.delete) && !locked;

  const [tab, setTab] = useState<Tab>("draw");
  const [drawn, setDrawn] = useState<string | null>(null);
  const [savedCopy, setSavedCopy] = useState<string | null>(null);
  const [saveError, setSaveError] = useState<string | null>(null);
  const [chosen, setChosen] = useState<SavedSignatureDto | null>(null);
  const [signing, setSigning] = useState(false);
  const create = savedSignatureQueries.useCreate();

  const dataUrl = tab === "draw" ? drawn : (chosen?.signature ?? null);

  async function saveForLater() {
    if (!drawn) return;
    setSaveError(null);
    try {
      await create.mutateAsync({ signature: drawn });
      setSavedCopy(drawn);
      toast.success("Signature saved.");
    } catch (error) {
      // BR-SIG-003: the 4th answers 409 with the server's own wording.
      setSaveError(apiErrorMessage(error, "Could not save the signature. Please try again."));
    }
  }

  async function sign() {
    if (!dataUrl) return;
    setSigning(true);
    try {
      await onSign(dataUrl);
      onClose();
    } catch (error) {
      toast.error(apiErrorMessage(error, "Could not sign. Please try again."));
    } finally {
      setSigning(false);
    }
  }

  const tabClass = cn(PILL_CLASS, SELECTED_CLASS);
  return (
    <>
      <DialogHeader>
        <DialogTitle>{title}</DialogTitle>
        <DialogDescription>{description ?? "Draw your signature, or choose one you saved before."}</DialogDescription>
      </DialogHeader>

      <TabsPrimitive.Root value={tab} onValueChange={(next) => setTab(next as Tab)} className="min-w-0 space-y-3">
        <TabsPrimitive.List aria-label="How to sign" className="flex gap-2">
          <TabsPrimitive.Trigger value="draw" className={tabClass} data-selected={tab === "draw" || undefined}>Draw</TabsPrimitive.Trigger>
          {canView ? (
            <TabsPrimitive.Trigger value="saved" className={tabClass} data-selected={tab === "saved" || undefined}>Saved</TabsPrimitive.Trigger>
          ) : null}
        </TabsPrimitive.List>

        {/* Kept mounted while Saved is shown, so the drawing survives a tab switch. */}
        <TabsPrimitive.Content value="draw" forceMount className="space-y-2 outline-none data-[state=inactive]:hidden">
          <SignHerePad
            onChange={(next) => { setDrawn(next); setSaveError(null); }}
            hint={canView
              ? "Draw with a mouse, finger or pen. Using a keyboard? Choose a signature on the Saved tab."
              : undefined}
          />
          {canSave ? (
            <Button
              type="button"
              variant="outline"
              size="sm"
              onClick={() => void saveForLater()}
              disabled={!drawn || create.isPending || savedCopy === drawn}
            >
              <IconDeviceFloppy aria-hidden />
              {create.isPending ? "Saving…" : savedCopy !== null && savedCopy === drawn ? "Saved" : "Save for later"}
            </Button>
          ) : null}
          {saveError ? <p role="alert" className="text-sm text-destructive">{saveError}</p> : null}
        </TabsPrimitive.Content>

        {canView ? (
          <TabsPrimitive.Content value="saved" className="outline-none">
            <SavedSignatureList selectedId={chosen?.id ?? null} onSelect={setChosen} canDelete={canDelete} />
          </TabsPrimitive.Content>
        ) : null}
      </TabsPrimitive.Root>

      {locked && canView ? (
        <p className="text-xs text-muted-foreground">Saving and deleting signatures is turned off in this read-only view.</p>
      ) : null}

      <DialogFooter>
        <Button type="button" variant="outline" onClick={onClose} disabled={signing}>Cancel</Button>
        <Button type="button" onClick={() => void sign()} disabled={!dataUrl || signing}>
          {signing ? "Signing…" : confirmLabel}
        </Button>
      </DialogFooter>
    </>
  );
}
