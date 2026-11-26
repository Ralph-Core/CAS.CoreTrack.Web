import { useId } from "react";
import { cn } from "@shared/lib/cn";
import { SELECTED_CLASS } from "@shared/coretrack/lib/pill";
import { formatScore } from "@shared/coretrack/lib/scoring";

/** One rating band (`EvaluationRatingBandDto`). */
export interface RatingScaleBand {
  ratingId: number;
  label: string;
  minScore: number;
  /** Display only; the band is picked by its minimum (BR-PEV-004). */
  maxScore?: number | null;
}

export interface RatingScaleCardProps {
  bands: readonly RatingScaleBand[];
  /** The band to highlight: the live one on a form, the saved one on a saved evaluation. Null: none. */
  activeRatingId?: number | null;
  /** The overall the highlight follows, shown in the card's status line. Null leaves the line empty. */
  overall?: number | null;
  /**
   * The band label for the status line. On a saved evaluation pass the SAVED label (BR-PEV-008): the
   * bands are the template's CURRENT ones, so a renamed, replaced or migrated band must not relabel it.
   * Omitted or null: the label of the highlighted band.
   */
  label?: string | null;
  /** Under the status line, e.g. "Preview. The score is saved when you submit." */
  note?: string;
  className?: string;
}

/** "4.90 – 5.00", or "4.90 and above" when the band has no maximum. */
function rangeText(band: RatingScaleBand): string {
  const min = formatScore(band.minScore, 2);
  return band.maxScore === null || band.maxScore === undefined ? `${min} and above` : `${min} – ${formatScore(band.maxScore, 2)}`;
}

/**
 * The prototype's rating scale: the template's bands as a row of tiles, lowest first, the current band
 * highlighted in the pill selection style (BR-PEV-004). The overall and its band are announced politely
 * as they change. Display only: the server picks and stores the band.
 */
export function RatingScaleCard({
  bands, activeRatingId = null, overall = null, label = null, note, className,
}: RatingScaleCardProps) {
  const titleId = useId();
  const ordered = [...bands].sort((a, b) => a.minScore - b.minScore);
  const active = ordered.find((band) => band.ratingId === activeRatingId) ?? null;
  const statusLabel = label ?? active?.label ?? "No band";

  return (
    <section
      aria-labelledby={titleId}
      className={cn("min-w-0 space-y-3 rounded-xl bg-card p-4 text-card-foreground ring-1 ring-foreground/10", className)}
    >
      <div className="flex flex-wrap items-baseline justify-between gap-2">
        <h3 id={titleId} className="text-sm font-semibold">Rating / Evaluation Scale</h3>
        {/* Always mounted, so screen readers register the live region before its first announcement. */}
        <p aria-live="polite" className="text-sm text-muted-foreground">
          {overall !== null ? (
            <>
              Overall <span className="font-semibold text-foreground tabular-nums">{formatScore(overall)}</span>
              {" · "}
              <span className="font-semibold text-foreground">{statusLabel}</span>
            </>
          ) : null}
        </p>
      </div>
      {ordered.length === 0 ? (
        <p className="text-sm text-muted-foreground">No rating scale is set up for this evaluation form.</p>
      ) : (
        // Auto-fit, not fixed columns: beside the Signatures panel five fixed tiles split long labels mid-word.
        <ol className="grid grid-cols-[repeat(auto-fit,minmax(9rem,1fr))] gap-2">
          {ordered.map((band) => {
            const selected = band.ratingId === activeRatingId;
            return (
              <li
                key={band.ratingId}
                data-selected={selected || undefined}
                aria-current={selected ? "true" : undefined}
                className={cn("min-w-0 rounded-xl border border-border bg-background px-3 py-2", SELECTED_CLASS)}
              >
                <p className="text-sm font-medium break-words">{band.label}</p>
                <p className="text-xs text-muted-foreground tabular-nums">{rangeText(band)}</p>
                {selected ? <span className="sr-only">(current band)</span> : null}
              </li>
            );
          })}
        </ol>
      )}
      {note ? <p className="text-xs text-muted-foreground">{note}</p> : null}
    </section>
  );
}
