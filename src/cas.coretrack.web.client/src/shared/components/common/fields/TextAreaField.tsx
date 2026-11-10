import { useFormContext } from "react-hook-form";
import { Label } from "@shared/components/ui/label";
import { Textarea } from "@shared/components/ui/textarea";

interface TextAreaFieldProps {
  name: string;
  label: string;
  rows?: number;
}

export function TextAreaField({ name, label, rows = 3 }: TextAreaFieldProps) {
  const { register, formState } = useFormContext();
  const error = formState.errors[name]?.message as string | undefined;

  return (
    <div className="space-y-1.5">
      <Label htmlFor={name}>{label}</Label>
      <Textarea id={name} rows={rows} {...register(name)} />
      {error ? <p className="text-sm text-destructive">{error}</p> : null}
    </div>
  );
}
