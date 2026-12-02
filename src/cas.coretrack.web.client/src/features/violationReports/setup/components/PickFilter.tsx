import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from "@shared/components/ui/select";

interface Props {
  label: string;
  allLabel: string;
  /** 0 = all. */
  value: number;
  options: { value: number; label: string }[];
  onChange: (value: number) => void;
}

/** A small "All ..." picker for a table toolbar. */
export function PickFilter({ label, allLabel, value, options, onChange }: Props) {
  return (
    <Select value={String(value)} onValueChange={(v) => onChange(Number(v))}>
      <SelectTrigger aria-label={label} className="w-full sm:w-56"><SelectValue placeholder={allLabel} /></SelectTrigger>
      <SelectContent>
        <SelectItem value="0">{allLabel}</SelectItem>
        {options.map((o) => <SelectItem key={o.value} value={String(o.value)}>{o.label}</SelectItem>)}
      </SelectContent>
    </Select>
  );
}
