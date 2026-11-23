import { IconChevronRight } from "@tabler/icons-react";
import { Link } from "react-router-dom";
import { countLabel } from "@features/dashboard/lib/homeView";
import type { HomeModuleDto } from "@features/dashboard/types";

const ROW = "flex items-center justify-between gap-3 px-4 py-3 text-sm";

export function ModuleRows({ modules }: { modules: readonly HomeModuleDto[] }) {
  return (
    <section aria-labelledby="home-modules" className="space-y-2">
      <h2 id="home-modules" className="text-base font-semibold">Waiting on you</h2>
      <ul className="divide-y divide-foreground/10 rounded-xl bg-card ring-1 ring-foreground/10">
        {modules.map((m) => (
          <li key={m.key}>
            {m.awaitingCount === null ? (
              <div className={`${ROW} text-muted-foreground`}>
                <span>{m.title}</span>
                <span aria-label="Not available yet">—</span>
              </div>
            ) : (
              <Link
                to={m.route}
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
        ))}
      </ul>
    </section>
  );
}
