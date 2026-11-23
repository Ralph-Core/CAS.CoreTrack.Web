import { IconChevronRight } from "@tabler/icons-react";
import { Link } from "react-router-dom";
import { countLabel, rowLink } from "@features/dashboard/lib/homeView";
import type { HomeModuleDto } from "@features/dashboard/types";

const ROW = "flex items-center justify-between gap-3 px-4 py-3 text-sm";

interface ModuleRowsProps {
  modules: readonly HomeModuleDto[];
  /** The caller's menu routes (see menuPaths); a row links only to one of these. */
  menuPaths: ReadonlySet<string>;
}

export function ModuleRows({ modules, menuPaths }: ModuleRowsProps) {
  return (
    <section aria-labelledby="home-modules" className="space-y-2">
      <h2 id="home-modules" className="text-base font-semibold">Waiting on you</h2>
      <ul className="divide-y divide-foreground/10 rounded-xl bg-card ring-1 ring-foreground/10">
        {modules.map((m) => {
          const to = rowLink(m, menuPaths);
          return (
            <li key={m.key}>
              {m.awaitingCount === null ? (
                <div className={`${ROW} text-muted-foreground`}>
                  <span>{m.title}</span>
                  <span>
                    <span aria-hidden="true">—</span>
                    <span className="sr-only">Not available yet</span>
                  </span>
                </div>
              ) : to === null ? (
                <div className={ROW}>
                  <span className="font-medium">{m.title}</span>
                  <span className="tabular-nums">{countLabel(m.awaitingCount)}</span>
                </div>
              ) : (
                <Link
                  to={to}
                  className={`${ROW} outline-none hover:bg-muted focus-visible:ring-3 focus-visible:ring-ring/50`}
                >
                  <span className="font-medium">{m.title}</span>
                  <span className="flex items-center gap-1 tabular-nums">
                    {countLabel(m.awaitingCount)}
                    <IconChevronRight aria-hidden className="size-4 text-muted-foreground" />
                  </span>
                </Link>
              )}
            </li>
          );
        })}
      </ul>
    </section>
  );
}
