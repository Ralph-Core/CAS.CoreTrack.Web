import { useState } from "react";
import { Input } from "@shared/components/ui/input";
import { Label } from "@shared/components/ui/label";
import { Button } from "@shared/components/ui/button";
import { CheckTileGroup } from "@shared/coretrack/components/CheckTileGroup";
import { FormSection } from "@shared/coretrack/components/FormSection";
import { PeriodPicker } from "@shared/coretrack/components/PeriodPicker";
import type { DateRange } from "@shared/coretrack/lib/period";
import { CHECK_OPTIONS } from "@app/pages/dev/demoData";
import { ShowcaseSection } from "@app/pages/dev/ShowcaseSection";

/** Form sections with the period picker and check tiles (with the conditional "Others" field). */
export function FormPartsDemo({ readOnly }: { readOnly: boolean }) {
  const [period, setPeriod] = useState<DateRange | null>(null);
  const [checks, setChecks] = useState<string[]>(["late"]);
  const [others, setOthers] = useState("");
  const [showErrors, setShowErrors] = useState(false);

  const periodError = showErrors && (!period?.start || !period?.end) ? "Choose the evaluation period." : undefined;
  const checkError = showErrors && checks.length === 0 ? "Choose at least one item." : undefined;

  return (
    <ShowcaseSection
      title="Form sections, period picker and check tiles"
      description="Title and explanation on the left, fields on the right (stacked on phones). “Show required errors” renders the inline error states."
    >
      <Button type="button" variant="outline" size="sm" aria-pressed={showErrors} onClick={() => setShowErrors((v) => !v)}>
        {showErrors ? "Hide required errors" : "Show required errors"}
      </Button>

      <FormSection
        title="Employee Information"
        description="Who the record is about and the period it covers."
        aside={<span className="rounded-full bg-muted px-2 py-0.5 text-xs text-muted-foreground">SFR3 department only</span>}
      >
        <PeriodPicker
          label="Evaluation Period"
          value={period}
          onChange={setPeriod}
          disabled={readOnly}
          error={periodError}
        />
        <p className="text-xs text-muted-foreground" aria-live="polite">
          Value: {period ? `${period.start || "—"} to ${period.end || "—"}` : "none"}
        </p>
      </FormSection>

      <FormSection title="Follow Through" description="Tick every item that applies. “Others” asks for details.">
        <CheckTileGroup
          label="Follow Through items"
          options={CHECK_OPTIONS}
          value={checks}
          onChange={setChecks}
          readOnly={readOnly}
          error={checkError}
          columns={2}
        >
          {checks.includes("others") ? (
            <div className="space-y-1.5">
              <Label htmlFor="dev-others">Others (please specify)</Label>
              <Input id="dev-others" value={others} onChange={(e) => setOthers(e.target.value)} readOnly={readOnly} />
            </div>
          ) : null}
        </CheckTileGroup>
      </FormSection>

      <FormSection title="Disabled checklist" description="The whole group disabled, three columns from large screens.">
        <CheckTileGroup
          label="OPS House Rules Violation"
          options={CHECK_OPTIONS.slice(0, 3)}
          value={["absent"]}
          onChange={() => undefined}
          disabled
          columns={3}
        />
      </FormSection>
    </ShowcaseSection>
  );
}
