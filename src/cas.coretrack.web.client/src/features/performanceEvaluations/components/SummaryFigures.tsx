import { StatusBadge } from "@shared/coretrack/components/StatusBadge";
import { formatScore } from "@shared/coretrack/lib/scoring";
import { ratingTone } from "@features/performanceEvaluations/lib/evaluationRules";

interface SummaryFiguresProps {
  /** The overall, 3 decimals (BR-PEV-003); null shows a dash. */
  overall: number | null | undefined;
  /** The band label (the saved one on a saved evaluation, BR-PEV-008). */
  label: string | null | undefined;
  /** The evaluation date, already formatted. */
  date: string;
}

/** The Evaluation Summary's three figures, in the old order: Overall Score, Remarks, Date. */
export function SummaryFigures({ overall, label, date }: SummaryFiguresProps) {
  const figures = [
    { key: "overall", term: "Overall Score", value: <span className="text-2xl font-semibold tabular-nums">{formatScore(overall)}</span> },
    { key: "remarks", term: "Remarks", value: label ? <StatusBadge status={label} tone={ratingTone(label)} /> : "—" },
    { key: "date", term: "Date", value: date },
  ];
  return (
    <dl className="grid gap-x-6 gap-y-3 sm:grid-cols-3">
      {figures.map((figure) => (
        <div key={figure.key} className="min-w-0 space-y-1">
          <dt className="text-sm text-muted-foreground">{figure.term}</dt>
          <dd className="text-sm font-semibold break-words">{figure.value}</dd>
        </div>
      ))}
    </dl>
  );
}
