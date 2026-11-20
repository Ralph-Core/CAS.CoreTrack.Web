import { useId, type ReactNode } from "react";
import { cn } from "@shared/lib/cn";

export interface FormSectionProps {
  title: string;
  /** One or two sentences on what the section is for; shown under the title. */
  description?: ReactNode;
  /** Small trailing content next to the title, e.g. a "SFR3 department only" tag. */
  aside?: ReactNode;
  /** The fields. */
  children: ReactNode;
  className?: string;
}

/**
 * A form page section: title and short explanation on the left, fields on the right.
 * Stacks below `md`. Sections divide with a top border, so a page is simply a list of them.
 */
export function FormSection({ title, description, aside, children, className }: FormSectionProps) {
  const headingId = useId();
  return (
    <section
      aria-labelledby={headingId}
      className={cn(
        "grid gap-x-8 gap-y-4 border-t border-border py-6 first:border-t-0 first:pt-0 md:grid-cols-[minmax(0,1fr)_minmax(0,2fr)]",
        className,
      )}
    >
      <div className="space-y-1">
        <div className="flex flex-wrap items-center gap-2">
          <h2 id={headingId} className="text-base font-semibold tracking-tight">
            {title}
          </h2>
          {aside}
        </div>
        {description ? <div className="text-sm text-muted-foreground">{description}</div> : null}
      </div>
      <div className="min-w-0 space-y-4">{children}</div>
    </section>
  );
}
