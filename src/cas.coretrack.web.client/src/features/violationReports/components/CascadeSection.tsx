import type { UseFormReturn } from "react-hook-form";
import { Skeleton } from "@shared/components/ui/skeleton";
import { FormSection } from "@shared/coretrack/components/FormSection";
import { LoadError } from "@features/scorecards/components/LoadError";
import { SpecificsField, TickStep } from "@features/violationReports/components/TickStep";
import type { OvrTickCascade } from "@features/violationReports/hooks/useOvrTickCascade";
import { OVR_RULES } from "@features/violationReports/lib/messages";
import type { OvrContentValues } from "@features/violationReports/schema";

interface CascadeSectionProps {
  form: UseFormReturn<OvrContentValues>;
  cascade: OvrTickCascade;
  disabled?: boolean;
}

const first = (messages: readonly (string | undefined)[]) => messages.find(Boolean);

/**
 * Violation Details (BR-OVR-001, BR-OVR-002): Violation; Offense Level once a violation is ticked; one Policy
 * Violation list per ticked level; Sanction once a level is ticked. "Others" rows ask "Please specify:".
 */
export function CascadeSection({ form, cascade, disabled = false }: CascadeSectionProps) {
  const errors = form.formState.errors;
  const { ticks } = cascade;
  const levelIndex = (levelId: number) => ticks.offenseLevelIds.indexOf(levelId);

  return (
    <FormSection
      title="Violation Details"
      description="Tick every violation that applies. The offense levels, policy violations and sanctions offered follow what is ticked above them."
    >
      {cascade.isLoading ? (
        <div className="space-y-2" aria-busy="true" aria-label="Loading the violation list">
          <Skeleton className="h-24 w-full rounded-lg" />
        </div>
      ) : cascade.error ? (
        <LoadError error={cascade.error} what="the violation list" onRetry={cascade.retry} />
      ) : (
        <div className="min-w-0 space-y-6" aria-busy={cascade.isUpdating || undefined}>
          <TickStep
            label="Violation" options={cascade.violationOptions} ticked={ticks.violations.map((v) => v.violationTypeId)}
            onChange={cascade.tickViolations} disabled={disabled}
            error={first([errors.violations?.message, ...ticks.violations.map((_, i) => errors.violations?.[i]?.violationTypeId?.message)])}
          >
            {ticks.violations.map((v, i) => v.requiresExplanation ? (
              <SpecificsField
                key={v.violationTypeId} control={form.control} name={`violations.${i}.specifics`} disabled={disabled}
                label={cascade.violationOptions.find((o) => o.id === v.violationTypeId)?.name ?? "Violation"}
                maxLength={OVR_RULES.maxViolationSpecificsLength}
              />
            ) : null)}
          </TickStep>

          {ticks.violations.length > 0 ? (
            <TickStep
              label="Offense Level" options={cascade.levelOptions} ticked={ticks.offenseLevelIds}
              onChange={cascade.tickLevels} disabled={disabled}
              description={cascade.levelOptions.length === 0 && cascade.isUpdating ? "Loading the offense levels..." : undefined}
              error={errors.offenseLevelIds?.message}
            />
          ) : null}

          {cascade.itemGroups.map((group) => (
            <TickStep
              key={group.levelId} label={`Policy Violation (${group.levelName})`} options={group.options}
              ticked={ticks.offenseItems.filter((i) => i.offenseLevelId === group.levelId).map((i) => i.offenseItemId)}
              onChange={(ids) => cascade.tickItems(group, ids)} disabled={disabled}
              description={group.options.length === 0 ? (cascade.isUpdating ? "Loading the policy violations..." : "No policy violation is set up for this level.") : undefined}
              error={first([
                errors.offenseLevelIds?.[levelIndex(group.levelId)]?.message,
                ...ticks.offenseItems.map((item, i) => (item.offenseLevelId === group.levelId ? errors.offenseItems?.[i]?.offenseItemId?.message : undefined)),
              ])}
            >
              {ticks.offenseItems.map((item, i) => item.offenseLevelId === group.levelId && item.requiresExplanation ? (
                <SpecificsField
                  key={item.offenseItemId} control={form.control} name={`offenseItems.${i}.specifics`} disabled={disabled}
                  label={group.options.find((o) => o.id === item.offenseItemId)?.name ?? "Policy violation"}
                  maxLength={OVR_RULES.maxOffenseSpecificsLength}
                />
              ) : null)}
            </TickStep>
          ))}

          {ticks.offenseLevelIds.length > 0 ? (
            <TickStep
              label="Sanction" options={cascade.sanctionOptions} ticked={ticks.sanctionTypeIds}
              onChange={cascade.tickSanctions} disabled={disabled}
              description={cascade.sanctionOptions.length === 0 && cascade.isUpdating ? "Loading the sanctions..." : undefined}
              error={first([errors.sanctionTypeIds?.message, ...ticks.sanctionTypeIds.map((_, i) => errors.sanctionTypeIds?.[i]?.message)])}
            />
          ) : null}
        </div>
      )}
    </FormSection>
  );
}
