import { formatDateTime } from "@shared/coretrack/lib/recordView";
import type { RecentActivityDto } from "@features/dashboard/types";

export function RecentActivity({ items }: { items: readonly RecentActivityDto[] }) {
  return (
    <section aria-labelledby="home-recent" className="space-y-2">
      <h2 id="home-recent" className="text-base font-semibold">Recent activity</h2>
      {items.length === 0 ? (
        <p className="rounded-xl bg-card px-4 py-6 text-center text-sm text-muted-foreground ring-1 ring-foreground/10">
          No recent activity yet. Updates on your records will show up here.
        </p>
      ) : (
        <ul className="divide-y divide-foreground/10 rounded-xl bg-card ring-1 ring-foreground/10">
          {items.map((r) => (
            <li
              key={`${r.module}-${r.recordId}-${r.at}`}
              className="flex flex-col gap-0.5 px-4 py-3 text-sm sm:flex-row sm:items-center sm:justify-between sm:gap-3"
            >
              <span className="min-w-0">
                <span className="font-medium">{r.subjectName}</span>
                <span className="text-muted-foreground"> · {r.moduleTitle} · {r.action}</span>
              </span>
              <time dateTime={r.at} className="shrink-0 text-xs text-muted-foreground">
                {formatDateTime(r.at)}
              </time>
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}
