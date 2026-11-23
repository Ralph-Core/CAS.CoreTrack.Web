import { SummaryTiles, type SummaryTile } from "@shared/coretrack/components/SummaryTiles";
import { TILE_ICONS } from "@features/dashboard/components/homeIcons";
import { tileTone, tileValueLabel } from "@features/dashboard/lib/homeView";
import type { HomeTileDto } from "@features/dashboard/types";

function toSummaryTile(tile: HomeTileDto): SummaryTile {
  return {
    key: tile.key,
    label: tile.label,
    // A tile no module feeds yet shows "—", never 0 or 0%; screen readers hear why.
    value:
      tile.value === null ? (
        <>
          <span aria-hidden="true">{tileValueLabel(tile)}</span>
          <span className="sr-only">Not available yet</span>
        </>
      ) : (
        tileValueLabel(tile)
      ),
    hint: tile.hint ?? undefined,
    icon: TILE_ICONS[tile.key],
    tone: tileTone(tile),
  };
}

/** The four Home summary tiles (Team Lead and above; BR-ACC-009). */
export function HomeTiles({ tiles }: { tiles: readonly HomeTileDto[] }) {
  if (tiles.length === 0) return null;
  // One per row on narrow phones: the long uppercase labels ("POLICY ACKNOWLEDGEMENT") do not
  // fit a half-width tile at 380 px without breaking mid-word.
  return (
    <SummaryTiles
      tiles={tiles.map(toSummaryTile)}
      label="Home summary"
      className="grid-cols-1 min-[480px]:grid-cols-2 lg:grid-cols-4"
    />
  );
}
