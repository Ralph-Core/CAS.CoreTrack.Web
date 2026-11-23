import { IconChevronRight } from "@tabler/icons-react";
import { Link } from "react-router-dom";
import { cn } from "@shared/lib/cn";
import { DEFAULT_MODULE_ICON, ICON_TINT, MODULE_ICONS } from "@features/dashboard/components/homeIcons";
import { rowLink, rowSentence } from "@features/dashboard/lib/homeView";
import type { HomeModuleDto } from "@features/dashboard/types";

const ROW = "flex items-center gap-4 px-5 py-4";

interface ModuleRowsProps {
  modules: readonly HomeModuleDto[];
  /** The caller's menu routes (see menuPaths); a row links only to one of these. */
  menuPaths: ReadonlySet<string>;
  className?: string;
}

function RowBody({ module, linked }: { module: HomeModuleDto; linked: boolean }) {
  const Icon = MODULE_ICONS[module.key] ?? DEFAULT_MODULE_ICON;
  const waiting = (module.awaitingCount ?? 0) >= 1;
  return (
    <>
      <span aria-hidden className={cn("grid size-10 shrink-0 place-items-center rounded-lg", ICON_TINT)}>
        <Icon className="size-5" />
      </span>
      <span className="min-w-0 flex-1">
        <span className="block font-medium break-words text-foreground">{module.recordsTitle}</span>
        <span
          className={cn(
            "block text-sm",
            waiting ? "text-primary dark:text-sidebar-primary" : "text-muted-foreground",
          )}
        >
          {rowSentence(module.awaitingCount)}
        </span>
      </span>
      {linked ? <IconChevronRight aria-hidden className="size-4 shrink-0 text-muted-foreground" /> : null}
    </>
  );
}

export function ModuleRows({ modules, menuPaths, className }: ModuleRowsProps) {
  return (
    <section
      aria-labelledby="home-modules"
      className={cn("min-w-0 overflow-hidden rounded-xl bg-card text-card-foreground ring-1 ring-foreground/10", className)}
    >
      <header className="border-b border-foreground/10 px-5 py-4">
        <h2 id="home-modules" className="text-base font-semibold">Modules</h2>
        <p className="text-sm text-muted-foreground">
          Your records in each module. Counts are documents waiting for your signature.
        </p>
      </header>
      <ul className="divide-y divide-foreground/10">
        {modules.map((m) => {
          const to = rowLink(m, menuPaths);
          return (
            <li key={m.key}>
              {to === null ? (
                <div className={ROW}>
                  <RowBody module={m} linked={false} />
                </div>
              ) : (
                <Link
                  to={to}
                  className={cn(
                    ROW,
                    "outline-none hover:bg-muted focus-visible:bg-muted focus-visible:ring-3 focus-visible:ring-ring/50 focus-visible:ring-inset",
                  )}
                >
                  <RowBody module={m} linked />
                </Link>
              )}
            </li>
          );
        })}
      </ul>
    </section>
  );
}
