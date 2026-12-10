import { useEffect, useState } from "react";
import { IconSignature } from "@tabler/icons-react";
import { cn } from "@shared/lib/cn";
import { formatDateTime } from "@shared/coretrack/lib/recordView";
import { DEFAULT_MODULE_ICON, ICON_TINT, MODULE_ICONS, isSignAction } from "@features/dashboard/components/homeIcons";
import { activitySentence } from "@features/dashboard/lib/homeView";
import { relativeTime } from "@features/dashboard/lib/relativeTime";
import type { RecentActivityDto } from "@features/dashboard/types";

/** The current time, refreshed every minute so "10 min ago" keeps counting while Home is open. */
function useNow(): Date {
  const [now, setNow] = useState(() => new Date());
  useEffect(() => {
    const id = window.setInterval(() => setNow(new Date()), 60_000);
    return () => window.clearInterval(id);
  }, []);
  return now;
}

interface RecentActivityProps {
  items: readonly RecentActivityDto[];
  className?: string;
}

export function RecentActivity({ items, className }: RecentActivityProps) {
  const now = useNow();
  return (
    <section
      aria-labelledby="home-recent"
      className={cn(
        "@container flex min-w-0 flex-col overflow-hidden rounded-xl bg-card text-card-foreground ring-1 ring-foreground/10",
        className,
      )}
    >
      <header className="shrink-0 border-b border-foreground/10 px-5 py-4">
        <h2 id="home-recent" className="text-base font-semibold">Recent activity</h2>
      </header>
      {items.length === 0 ? (
        <p className="px-5 py-8 text-center text-sm text-muted-foreground">
          No recent activity yet. Updates on your records will show up here.
        </p>
      ) : (
        // When the parent caps the card's height, the list scrolls under the fixed header.
        // tabIndex lets keyboard users scroll it: the rows hold no focusable controls.
        <ul
          tabIndex={0}
          aria-labelledby="home-recent"
          className="min-h-0 flex-1 divide-y divide-foreground/10 overflow-y-auto overscroll-contain px-5 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring focus-visible:ring-inset"
        >
          {items.map((r) => {
            const Icon = isSignAction(r) ? IconSignature : (MODULE_ICONS[r.module] ?? DEFAULT_MODULE_ICON);
            return (
              <li key={`${r.module}-${r.recordId}-${r.at}`} className="flex items-start gap-3 py-4">
                <span aria-hidden className={cn("grid size-8 shrink-0 place-items-center rounded-md", ICON_TINT)}>
                  <Icon className="size-4" />
                </span>
                {/* The time sits under the sentence in a narrow card, on the right from 20rem. */}
                <span className="flex min-w-0 flex-1 flex-col @xs:flex-row @xs:justify-between @xs:gap-3">
                  <span className="min-w-0 text-sm leading-6 break-words">{activitySentence(r)}</span>
                  <time
                    dateTime={r.at}
                    title={formatDateTime(r.at)}
                    className="shrink-0 text-xs leading-6 whitespace-nowrap text-muted-foreground"
                  >
                    {relativeTime(r.at, now)}
                  </time>
                </span>
              </li>
            );
          })}
        </ul>
      )}
    </section>
  );
}
