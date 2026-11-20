import { useState } from "react";
import { IconSignature } from "@tabler/icons-react";
import { Button } from "@shared/components/ui/button";
import { SignHerePad } from "@shared/coretrack/components/SignHerePad";
import { SignatureDialog } from "@shared/coretrack/components/SignatureDialog";
import { cornerAlpha, describeDataUrl } from "@app/pages/dev/demoData";
import { ShowcaseSection, StateLabel } from "@app/pages/dev/ShowcaseSection";

function Readout({ label, value, alpha }: { label: string; value: string | null; alpha: number | null }) {
  return (
    <div className="space-y-1 rounded-lg bg-muted/50 p-3 text-xs" aria-live="polite">
      <p className="font-medium">{label}</p>
      <p data-testid={`${label}-readout`}>{describeDataUrl(value)}</p>
      {value ? <p>Top-left pixel alpha: {alpha ?? "…"} {alpha === 0 ? "(transparent)" : ""}</p> : null}
      {value ? (
        <div className="flex h-16 items-center justify-center rounded-md border border-dashed bg-background">
          <img src={value} alt={`${label} preview`} className="max-h-full max-w-full object-contain dark:invert" />
        </div>
      ) : null}
    </div>
  );
}

/** Sign-here pad on its own, and the Draw | Saved dialog (saved signatures go through MSW). */
export function SignatureDemo({ readOnly }: { readOnly: boolean }) {
  const [padValue, setPadValue] = useState<string | null>(null);
  const [padAlpha, setPadAlpha] = useState<number | null>(null);
  const [chosen, setChosen] = useState<string | null>(null);
  const [chosenAlpha, setChosenAlpha] = useState<number | null>(null);
  const [open, setOpen] = useState(false);

  function track(value: string | null, set: (v: string | null) => void, setAlpha: (a: number | null) => void) {
    set(value);
    setAlpha(null);
    if (value) void cornerAlpha(value).then(setAlpha, () => setAlpha(-1));
  }

  return (
    <ShowcaseSection
      title="Signatures"
      description="The dashed pad exports a transparent PNG data URL under the 1,000,000-character cap. The dialog offers Draw and Saved (max 3; the 4th save shows the server's message). Read-only turns off saving and deleting."
    >
      <div className="grid gap-6 lg:grid-cols-2">
        <div className="space-y-3">
          <StateLabel>Sign-here pad</StateLabel>
          <SignHerePad onChange={(value) => track(value, setPadValue, setPadAlpha)} />
          <Readout label="Pad" value={padValue} alpha={padAlpha} />
          <StateLabel>Disabled, with an error</StateLabel>
          <SignHerePad label="Employee signature" onChange={() => undefined} disabled error="Draw your signature first." height={96} />
        </div>
        <div className="space-y-3">
          <StateLabel>Signature dialog</StateLabel>
          <Button onClick={() => setOpen(true)}>
            <IconSignature aria-hidden />
            Open signature dialog
          </Button>
          <Readout label="Dialog" value={chosen} alpha={chosenAlpha} />
        </div>
      </div>
      <SignatureDialog
        open={open}
        onOpenChange={setOpen}
        readOnly={readOnly}
        onSign={(dataUrl) => track(dataUrl, setChosen, setChosenAlpha)}
      />
    </ShowcaseSection>
  );
}
