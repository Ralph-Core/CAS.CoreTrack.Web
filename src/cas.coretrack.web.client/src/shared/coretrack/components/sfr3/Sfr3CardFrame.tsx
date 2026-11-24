import { useId, type ReactNode } from "react";
import { cn } from "@shared/lib/cn";
import { SFR3_TAG_TEXT } from "@shared/coretrack/lib/sfr3";

/** The small "SFR3 department only" tag (prototype). Neutral: it labels, it does not warn. */
export function Sfr3Tag({ className }: { className?: string }) {
  return (
    <span className={cn("rounded-full border border-border bg-muted px-2 py-0.5 text-xs font-medium text-muted-foreground", className)}>
      {SFR3_TAG_TEXT}
    </span>
  );
}

interface Sfr3CardFrameProps {
  title: string;
  description: string;
  children: ReactNode;
  className?: string;
}

/** Card surface shared by the two SFR3 cards: title, the tag, a one-line description, then the table. */
export function Sfr3CardFrame({ title, description, children, className }: Sfr3CardFrameProps) {
  const titleId = useId();
  return (
    <section
      aria-labelledby={titleId}
      className={cn("min-w-0 space-y-3 rounded-xl bg-card p-4 text-card-foreground ring-1 ring-foreground/10", className)}
    >
      <div className="space-y-1">
        <div className="flex flex-wrap items-center gap-2">
          <h3 id={titleId} className="text-base font-semibold">{title}</h3>
          <Sfr3Tag />
        </div>
        <p className="text-sm text-muted-foreground">{description}</p>
      </div>
      {children}
    </section>
  );
}
