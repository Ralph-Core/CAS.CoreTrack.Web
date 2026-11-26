/**
 * Performance Evaluation arithmetic for the live preview (BR-PEV-001 to BR-PEV-004). A pure mirror of
 * `EvaluationScoring` (`src/CAS.CoreTrack.Application/Features/PerformanceEvaluations/EvaluationScoring.cs`):
 * the SERVER is the authority and stores the result; this only shows what the save will give.
 *
 * Exact arithmetic: every score and weight is a short decimal, so each is read as an exact fraction
 * (BigInt numerator / denominator) and nothing is rounded until the one rounding of the overall, to 3
 * decimals, half away from zero. A double would put 4.8995 at 4.89949999… and round it down; here it is
 * exactly 4.8995 and rounds to 4.900, as the server's `decimal` does.
 *
 * The one place the two can differ: C# `decimal` rounds a repeating average (13/3) at its 28th digit,
 * so an overall that is EXACTLY on a .xxx5 midpoint through thirds or sevenths could round the other
 * way on the server. The preview is display only; the saved overall and label come from the server.
 */

interface Fraction {
  n: bigint;
  d: bigint;
}

const ZERO: Fraction = { n: 0n, d: 1n };
const HUNDRED = 100n;
const OVERALL_SCALE = 1000n; // 3 decimals (decimal(6,3))

/**
 * A decimal number or numeric string as an exact fraction; null when it is not a finite number.
 *
 * @example
 * parseDecimal("4.85") // → { n: 485n, d: 100n }
 * parseDecimal(30)     // → { n: 30n, d: 1n }
 * parseDecimal("")     // → null
 */
function parseDecimal(value: number | string): Fraction | null {
  const text = typeof value === "number" ? (Number.isFinite(value) ? String(value) : "") : value.trim();
  const match = /^([+-]?)(\d*)(?:\.(\d*))?(?:e([+-]?\d+))?$/i.exec(text);
  if (!match || (match[2] === "" && (match[3] ?? "") === "")) return null;
  const [, sign, whole, fraction = "", exponent = "0"] = match;
  let n = BigInt(`${whole}${fraction}` || "0");
  let d = 10n ** BigInt(fraction.length);
  const shift = Number(exponent);
  if (shift > 0) n *= 10n ** BigInt(shift);
  if (shift < 0) d *= 10n ** BigInt(-shift);
  return { n: sign === "-" ? -n : n, d };
}

const add = (a: Fraction, b: Fraction): Fraction => ({ n: a.n * b.d + b.n * a.d, d: a.d * b.d });
const times = (a: Fraction, b: Fraction): Fraction => ({ n: a.n * b.n, d: a.d * b.d });
const over = (a: Fraction, divisor: bigint): Fraction => ({ n: a.n, d: a.d * divisor });

/** Valid scores only; a blank or non-numeric entry is left out (the server never receives one). */
function fractions(values: readonly (number | string | null | undefined)[]): Fraction[] {
  return values.flatMap((value) => {
    if (value === null || value === undefined) return [];
    const parsed = parseDecimal(value);
    return parsed ? [parsed] : [];
  });
}

function average(values: readonly Fraction[]): Fraction {
  if (values.length === 0) return ZERO;
  return over(values.reduce(add, ZERO), BigInt(values.length));
}

/** Rounded once to `scale` (10^decimals), half away from zero, as an integer count of that unit. */
function roundToUnits(value: Fraction, scale: bigint): bigint {
  const negative = (value.n < 0n) !== (value.d < 0n);
  const n = value.n < 0n ? -value.n : value.n;
  const d = value.d < 0n ? -value.d : value.d;
  const units = (n * scale * 2n + d) / (2n * d); // floor(x + 1/2) on the magnitude
  return negative ? -units : units;
}

function unitsToText(units: bigint, decimals: number): string {
  const negative = units < 0n;
  const digits = (negative ? -units : units).toString().padStart(decimals + 1, "0");
  const text = decimals > 0 ? `${digits.slice(0, -decimals)}.${digits.slice(-decimals)}` : digits;
  return negative ? `-${text}` : text;
}

/** One template section as scored: its weight as a percentage (30 = 30%) and its criterion scores. */
export interface ScoringSection {
  percentage: number | string;
  scores: readonly (number | string | null | undefined)[];
}

/** BR-PEV-002: the section's weighted contribution, average × percentage / 100, UNROUNDED. */
function sectionFraction(section: ScoringSection): Fraction {
  const percentage = parseDecimal(section.percentage) ?? ZERO;
  const scores = fractions(section.scores);
  if (scores.length === 0) return ZERO; // an unscored section adds 0
  return over(times(average(scores), percentage), HUNDRED);
}

/** BR-PEV-002 / BR-PEV-003: the overall as an exact fraction, before its one rounding. */
function overallFraction(sections: readonly ScoringSection[]): Fraction {
  const weighted = sections.some((s) => {
    const p = parseDecimal(s.percentage);
    return p !== null && p.n * p.d > 0n;
  });
  if (weighted) return sections.map(sectionFraction).reduce(add, ZERO); // literal divisor of 100, no re-weighting
  return average(fractions(sections.flatMap((s) => s.scores))); // flat-mean fallback (old portal)
}

/**
 * BR-PEV-002 / BR-PEV-003: the overall, rounded ONCE to 3 decimals, half away from zero.
 *
 * @example
 * overallScore([{ percentage: 30, scores: [3, 3, 3] }, { percentage: 35, scores: [4, 4] }, { percentage: 35, scores: [5] }])
 * // → 4.05   (0.9 + 1.4 + 1.75)
 * overallScore([{ percentage: 100, scores: ["4.8995"] }]) // → 4.9   (never 4.899)
 * overallScore([{ percentage: 0, scores: [4, 5] }])         // → 4.5   (flat mean)
 */
export function overallScore(sections: readonly ScoringSection[]): number {
  return Number(unitsToText(roundToUnits(overallFraction(sections), OVERALL_SCALE), 3));
}

/**
 * The section's weighted contribution for display, 3 decimals. The overall is never the sum of these
 * rounded figures: it is rounded once from the exact sum (BR-PEV-003).
 *
 * @example
 * sectionRatingText([4, 4, 5], 30) // → "1.300"
 * sectionRatingText([], 35)        // → "0.000"
 */
export function sectionRatingText(scores: ScoringSection["scores"], percentage: number | string): string {
  return unitsToText(roundToUnits(sectionFraction({ percentage, scores }), OVERALL_SCALE), 3);
}

/**
 * A score or rating shown to a fixed number of decimals, half away from zero, without double rounding
 * error (`(1.0005).toFixed(3)` is "1.000"). Null or not a number shows an em dash.
 *
 * @example
 * formatScore(4.9)                  // → "4.900"
 * formatScore(1.2999999999999998)   // → "1.300"
 * formatScore("4.5", 2)             // → "4.50"
 * formatScore(null)                 // → "—"
 */
export function formatScore(value: number | string | null | undefined, decimals = 3): string {
  if (value === null || value === undefined) return "—";
  const parsed = parseDecimal(value);
  return parsed ? unitsToText(roundToUnits(parsed, 10n ** BigInt(decimals)), decimals) : "—";
}

/**
 * BR-PEV-004: the band with the highest minimum the (already rounded) overall reaches, so a boundary
 * score gets the higher band and 4.899 is Exceeds, never a gap. Null when none is reached.
 *
 * @example
 * const bands = [{ minScore: 4.9 }, { minScore: 4 }, { minScore: 3 }, { minScore: 2 }, { minScore: 0 }];
 * ratingBand(4, bands)     // → { minScore: 4 }   (Exceeds)
 * ratingBand(4.899, bands) // → { minScore: 4 }   (Exceeds)
 * ratingBand(4.9, bands)   // → { minScore: 4.9 } (Outstanding)
 * ratingBand(-1, bands)    // → null
 */
export function ratingBand<T extends { minScore: number | string }>(overall: number, bands: readonly T[]): T | null {
  const score = parseDecimal(overall);
  if (!score) return null;
  let best: { band: T; min: Fraction } | null = null;
  for (const band of bands) {
    const min = parseDecimal(band.minScore);
    if (!min) continue;
    const reaches = score.n * min.d >= min.n * score.d; // denominators are positive
    if (reaches && (best === null || min.n * best.min.d > best.min.n * min.d)) best = { band, min };
  }
  return best?.band ?? null;
}
