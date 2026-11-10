import { useFormContext } from "react-hook-form";
import { Input } from "@shared/components/ui/input";
import { Label } from "@shared/components/ui/label";

interface TextFieldProps {
  name: string;
  label: string;
  placeholder?: string;
  type?: "text" | "email" | "password";
}

export function TextField({ name, label, placeholder, type = "text" }: TextFieldProps) {
  const { register, formState } = useFormContext();
  const error = formState.errors[name]?.message as string | undefined;

  return (
    <div className="space-y-1.5">
      <Label htmlFor={name}>{label}</Label>
      <Input id={name} type={type} placeholder={placeholder} {...register(name)} />
      {error ? <p className="text-sm text-destructive">{error}</p> : null}
    </div>
  );
}
