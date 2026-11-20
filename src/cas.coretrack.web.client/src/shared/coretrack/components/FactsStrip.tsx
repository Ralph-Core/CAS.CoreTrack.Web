import type { ReactNode } from "react";
import { cn } from "@shared/lib/cn";

export interface RecordFact {
  label: string;
  /** Empty values show an em dash. */
  value: ReactNode;
}

export interface FactsStripProps {
  facts: readonly RecordFact[];
  className?: string;
}

/** The record page's row of key facts (department, period, dates...), wrapping on small screens. */
export function FactsStrip({ facts, className }: FactsStripProps) {
  if (facts.length === 0) return null;
  return (
    <dl
      className={cn(
        "grid grid-cols-2 gap-x-6 gap-y-3 border-t border-border pt-4 sm:grid-cols-3 lg:grid-cols-[repeat(auto-fit,minmax(9rem,1fr))]",
        className,
      )}
    >
      {facts.map((fact) => (
        <div key={fact.label} className="min-w-0">
          <dt className="text-xs text-muted-foreground">{fact.label}</dt>
          <dd className="truncate text-sm font-medium">
            {fact.value === null || fact.value === undefined || fact.value === "" ? "—" : fact.value}
          </dd>
        </div>
      ))}
    </dl>
  );
}
