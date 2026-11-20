import { useId, type ReactNode } from "react";

/** A titled card on the dev showcase page. */
export function ShowcaseSection({
  title, description, children,
}: { title: string; description?: ReactNode; children: ReactNode }) {
  const id = useId();
  return (
    <section aria-labelledby={id} className="space-y-4 rounded-xl bg-card p-4 ring-1 ring-foreground/10 sm:p-6">
      <div className="space-y-1">
        <h2 id={id} className="text-lg font-semibold">{title}</h2>
        {description ? <p className="text-sm text-muted-foreground">{description}</p> : null}
      </div>
      {children}
    </section>
  );
}

/** A small "state" caption above an example. */
export function StateLabel({ children }: { children: ReactNode }) {
  return <p className="text-xs font-medium tracking-wide text-muted-foreground uppercase">{children}</p>;
}
