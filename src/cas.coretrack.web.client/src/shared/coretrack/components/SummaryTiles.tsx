import type { ComponentType, ReactNode } from "react";
import { Skeleton } from "@shared/components/ui/skeleton";
import { cn } from "@shared/lib/cn";
import { SELECTED_CLASS } from "@shared/coretrack/lib/pill";

export interface SummaryTile {
  key: string;
  label: string;
  /** The figure, already formatted ("12", "87.5%"). `null` shows an em dash. */
  value: ReactNode;
  /** Small line under the figure, e.g. "3 this week". */
  hint?: ReactNode;
  icon?: ComponentType<{ className?: string }>;
  /** Red figure for the single most important metric on the page. Use on one tile at most. */
  accent?: boolean;
  /** Makes the tile a button, e.g. a status filter. */
  onSelect?: () => void;
  /** With `onSelect`: the tile is the active filter (pill selection style). */
  selected?: boolean;
}

export interface SummaryTilesProps {
  tiles: readonly SummaryTile[];
  /** Shows placeholders for `placeholderCount` tiles while figures load. */
  isLoading?: boolean;
  placeholderCount?: number;
  /** Accessible name for the group, e.g. "Scorecard summary". */
  label?: string;
  className?: string;
}

/** The dashboard's row of figure tiles: 2 per row on phones, 4 from `lg`. */
export function SummaryTiles({
  tiles, isLoading = false, placeholderCount = 4, label = "Summary", className,
}: SummaryTilesProps) {
  const grid = cn("grid grid-cols-2 gap-3 lg:grid-cols-4", className);

  if (isLoading) {
    return (
      <div className={grid} aria-busy="true" aria-label={label} role="group">
        {Array.from({ length: placeholderCount }, (_, i) => (
          <div key={i} className="space-y-2 rounded-xl bg-card p-4 ring-1 ring-foreground/10">
            <Skeleton className="h-3 w-24" />
            <Skeleton className="h-7 w-12" />
          </div>
        ))}
      </div>
    );
  }

  return (
    <ul className={grid} aria-label={label}>
      {tiles.map((tile) => (
        <li key={tile.key} className="min-w-0">
          {tile.onSelect ? (
            <button
              type="button"
              onClick={tile.onSelect}
              aria-pressed={tile.selected ?? false}
              data-selected={tile.selected || undefined}
              className={cn(
                TILE_CLASS,
                "w-full text-left outline-none hover:bg-muted focus-visible:ring-3 focus-visible:ring-ring/50",
                SELECTED_CLASS,
                "data-selected:ring-primary/25",
              )}
            >
              <TileBody tile={tile} />
            </button>
          ) : (
            <div className={TILE_CLASS}>
              <TileBody tile={tile} />
            </div>
          )}
        </li>
      ))}
    </ul>
  );
}

const TILE_CLASS =
  "flex h-full flex-col gap-1 rounded-xl border border-transparent bg-card p-4 text-card-foreground ring-1 ring-foreground/10 transition-colors";

function TileBody({ tile }: { tile: SummaryTile }) {
  const Icon = tile.icon;
  return (
    <>
      <span className="flex items-center justify-between gap-2 text-xs font-medium text-muted-foreground">
        <span className="truncate">{tile.label}</span>
        {Icon ? <Icon aria-hidden className={cn("size-4 shrink-0", tile.accent && "text-primary")} /> : null}
      </span>
      <span className={cn("text-2xl font-semibold tabular-nums", tile.accent && "text-primary")}>
        {tile.value === null || tile.value === undefined ? "—" : tile.value}
      </span>
      {tile.hint ? <span className="text-xs text-muted-foreground">{tile.hint}</span> : null}
    </>
  );
}
