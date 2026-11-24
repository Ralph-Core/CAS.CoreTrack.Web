import { useState } from "react";
import { IconSignature, IconX } from "@tabler/icons-react";
import { Button } from "@shared/components/ui/button";
import { SignHerePad } from "@shared/coretrack/components/SignHerePad";
import { SignatureDialog } from "@shared/coretrack/components/SignatureDialog";
import { isPngDataUrl } from "@shared/coretrack/lib/recordView";

interface SignatureFieldProps {
  /** Visible label, e.g. "Supervisor Signature". */
  label: string;
  /** D5 PNG data URL, or "" for none. */
  value: string;
  onChange: (dataUrl: string) => void;
  error?: string;
  /** The signer's name and its caption under the pad (old form: name, then "Supervisor's Name"). */
  signerName?: string | null;
  signerCaption?: string;
  disabled?: boolean;
}

/**
 * The form's signature: the dashed "Sign Here" pad, or a signature chosen in the shared
 * SignatureDialog (Draw / Saved, max 3 saved). Saved is the keyboard route, since a pad cannot be
 * drawn on with a keyboard. Holds no value of its own: the form does.
 */
export function SignatureField({
  label, value, onChange, error, signerName, signerCaption, disabled = false,
}: SignatureFieldProps) {
  const [dialogOpen, setDialogOpen] = useState(false);
  const [chosen, setChosen] = useState(false);
  const [padKey, setPadKey] = useState(0);

  function clearChosen() {
    setChosen(false);
    setPadKey((key) => key + 1);
    onChange("");
  }

  return (
    <div className="space-y-2">
      {chosen && isPngDataUrl(value) ? (
        <div className="space-y-1.5">
          <p className="text-sm font-medium">{label}</p>
          <div className="flex h-40 items-center justify-center rounded-lg border-2 border-dashed border-border bg-background p-2">
            <img src={value} alt={`${label}: chosen signature`} className="max-h-full max-w-full object-contain dark:invert" />
          </div>
          <Button type="button" variant="ghost" size="sm" onClick={clearChosen} disabled={disabled}>
            <IconX aria-hidden />
            Remove signature
          </Button>
        </div>
      ) : (
        <SignHerePad
          key={padKey}
          label={label}
          disabled={disabled}
          error={error}
          onChange={(dataUrl) => onChange(dataUrl ?? "")}
          hint="Draw with a mouse, finger or pen, or use a saved signature."
        />
      )}
      {chosen && error ? <p role="alert" className="text-sm text-destructive">{error}</p> : null}

      <Button type="button" variant="outline" size="sm" onClick={() => setDialogOpen(true)} disabled={disabled}>
        <IconSignature aria-hidden />
        Use a saved signature
      </Button>

      {signerName ? (
        <div>
          <p className="text-base font-semibold">{signerName}</p>
          {signerCaption ? <p className="text-sm text-muted-foreground">{signerCaption}</p> : null}
        </div>
      ) : null}

      <SignatureDialog
        open={dialogOpen}
        onOpenChange={setDialogOpen}
        title={label}
        onSign={(dataUrl) => {
          setChosen(true);
          onChange(dataUrl);
        }}
      />
    </div>
  );
}
