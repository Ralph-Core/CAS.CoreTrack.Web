import { useFormContext } from "react-hook-form";
import { Input } from "@shared/components/ui/input";
import { Label } from "@shared/components/ui/label";

interface NumberFieldProps {
  name: string;
  label: string;
  step?: string;
}

export function NumberField({ name, label, step = "1" }: NumberFieldProps) {
  const { register, formState } = useFormContext();
  const error = formState.errors[name]?.message as string | undefined;

  return (
    <div className="space-y-1.5">
      <Label htmlFor={name}>{label}</Label>
      <Input id={name} type="number" step={step} {...register(name, { valueAsNumber: true })} />
      {error ? <p className="text-sm text-destructive">{error}</p> : null}
    </div>
  );
}
