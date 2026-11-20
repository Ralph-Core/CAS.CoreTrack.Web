import { useState } from "react";
import { IconDownload, IconSignature } from "@tabler/icons-react";
import { toast } from "sonner";
import { Button } from "@shared/components/ui/button";
import { cn } from "@shared/lib/cn";
import { CheckTileGroup } from "@shared/coretrack/components/CheckTileGroup";
import { RecordPageShell } from "@shared/coretrack/components/RecordPageShell";
import { SignatureDialog } from "@shared/coretrack/components/SignatureDialog";
import { PILL_CLASS, SELECTED_CLASS } from "@shared/coretrack/lib/pill";
import type { SignatureEntry } from "@shared/coretrack/lib/recordView";
import { CHECK_OPTIONS, UNSAFE_SIGNATURE, delay, demoSignature } from "@app/pages/dev/demoData";
import { ShowcaseSection } from "@app/pages/dev/ShowcaseSection";

type Mode = "pending" | "completed" | "unsafe";
const MODES: Record<Mode, string> = { pending: "Pending", completed: "Completed (locked)", unsafe: "Unsafe image data" };

/** Record page shell in its states; signing the Pending record through the dialog completes it. */
export function RecordShellDemo() {
  const [mode, setMode] = useState<Mode>("pending");
  const [supervisorSig] = useState(() => demoSignature("M. Santos"));
  const [sampleEmployeeSig] = useState(() => demoSignature("Juan D. Cruz"));
  const [employeeSig, setEmployeeSig] = useState<string | null>(null);
  const [signOpen, setSignOpen] = useState(false);

  const completed = mode !== "pending";
  const signatures: SignatureEntry[] = [
    { role: "Supervisor", label: "Supervisor", signerName: "Maria Santos", signedAt: "2026-11-20T09:15:00", imageDataUrl: supervisorSig },
    completed
      ? {
          role: "Employee", label: "Employee", signerName: "Juan Dela Cruz", signedAt: "2026-11-21T14:02:00",
          imageDataUrl: mode === "unsafe" ? UNSAFE_SIGNATURE : (employeeSig ?? sampleEmployeeSig),
        }
      : { role: "Employee", label: "Employee" },
  ];

  async function sign(dataUrl: string) {
    await delay(500); // the page would call its module's sign endpoint here
    setEmployeeSig(dataUrl);
    setMode("completed");
    toast.success("Record signed.");
  }

  return (
    <ShowcaseSection
      title="Record page shell"
      description="Avatar header, facts strip, lock banner after signing, and the Signatures panel with its timeline. “Unsafe image data” passes a non-PNG data URL, which the panel refuses to render."
    >
      <div role="group" aria-label="Record state" className="flex flex-wrap gap-2">
        {(Object.keys(MODES) as Mode[]).map((key) => (
          <button
            key={key}
            type="button"
            aria-pressed={mode === key}
            data-selected={mode === key || undefined}
            className={cn(PILL_CLASS, SELECTED_CLASS)}
            onClick={() => setMode(key)}
          >
            {MODES[key]}
          </button>
        ))}
      </div>

      <RecordPageShell
        person={{ name: "Juan Dela Cruz", subtitle: "Customer Service Representative · Team Alpha" }}
        recordLabel="Scorecard #31"
        status={completed ? "Completed" : "Pending"}
        locked={completed}
        actions={<Button variant="outline" size="sm" onClick={() => toast("Downloading…")}><IconDownload aria-hidden />Download</Button>}
        facts={[
          { label: "Department", value: "Operations - SFR3 (American Ave)" },
          { label: "Evaluation date", value: "Nov 20, 2026" },
          { label: "Period", value: "Nov 1 – Nov 30, 2026" },
          { label: "Business unit", value: "" },
        ]}
        signatures={{
          signatures,
          status: completed ? "Completed" : "Pending",
          created: { at: "2026-11-20T09:00:00", by: "Maria Santos" },
          footer: completed ? null : (
            <Button className="w-full" onClick={() => setSignOpen(true)}>
              <IconSignature aria-hidden />
              Sign Here
            </Button>
          ),
        }}
      >
        <div className="space-y-4 rounded-xl bg-card p-4 ring-1 ring-foreground/10">
          <h2 className="text-base font-semibold">Summary Report</h2>
          <p className="text-sm text-muted-foreground">
            Met the quality target for the period. Two late arrivals were discussed and a plan agreed.
          </p>
          <CheckTileGroup
            label="Follow Through"
            options={CHECK_OPTIONS.slice(0, 4)}
            value={["late", "quality"]}
            onChange={() => undefined}
            readOnly={completed}
          />
        </div>
      </RecordPageShell>

      <SignatureDialog open={signOpen} onOpenChange={setSignOpen} onSign={sign} title="Sign Scorecard #31" />
    </ShowcaseSection>
  );
}
