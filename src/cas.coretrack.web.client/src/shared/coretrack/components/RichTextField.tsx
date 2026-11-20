import { lazy, Suspense, useId, type ReactNode } from "react";
import { Skeleton } from "@shared/components/ui/skeleton";
import { cn } from "@shared/lib/cn";

// The editor (react-quill-new + Quill + its CSS) is a separate chunk, loaded on first use.
const RichTextEditor = lazy(() => import("@shared/coretrack/components/RichTextEditor"));

export interface RichTextFieldProps {
  label: string;
  /** HTML. "" when empty (Quill's empty `<p><br></p>` is reported as ""). */
  value: string;
  onChange: (html: string) => void;
  onBlur?: () => void;
  description?: ReactNode;
  placeholder?: string;
  /** Locked or view-only record: shows the text, no toolbar. */
  readOnly?: boolean;
  /** Inline error, e.g. from yup or applyServerErrors. */
  error?: string;
  /** Editing area height. Default "8rem". */
  minHeight?: string;
  className?: string;
}

/**
 * D4 rich text: the old portal's editor (react-quill-new) with a minimal toolbar (bold,
 * italic, underline, lists, link). Value in, HTML out.
 *
 * HTML is sanitised on the server on save (module plans add the server sanitiser); never
 * render this HTML with dangerouslySetInnerHTML without the server-sanitised copy.
 *
 * Controlled, so use it with react-hook-form's `Controller`:
 *
 * @example
 * <Controller
 *   name="concern"
 *   control={form.control}
 *   render={({ field, fieldState }) => (
 *     <RichTextField
 *       label="Concern"
 *       value={field.value ?? ""}
 *       onChange={field.onChange}
 *       onBlur={field.onBlur}
 *       error={fieldState.error?.message}
 *     />
 *   )}
 * />
 */
export function RichTextField({
  label, value, onChange, onBlur, description, placeholder, readOnly = false, error,
  minHeight = "8rem", className,
}: RichTextFieldProps) {
  const baseId = useId();
  const labelId = `${baseId}-label`;
  const descriptionId = description ? `${baseId}-description` : "";
  const errorId = error ? `${baseId}-error` : "";
  const describedBy = [descriptionId, errorId].filter(Boolean).join(" ") || undefined;

  return (
    <div className={cn("min-w-0 space-y-1.5", className)}>
      <p id={labelId} className="text-sm font-medium">{label}</p>
      {description ? <div id={descriptionId} className="text-sm text-muted-foreground">{description}</div> : null}
      <div
        className="ct-rich-text"
        data-invalid={error ? true : undefined}
        data-readonly={readOnly || undefined}
        style={{ ["--ct-rich-text-min-height" as string]: minHeight }}
      >
        <Suspense fallback={<Skeleton aria-label={`Loading ${label} editor`} className="rounded-lg" style={{ height: `calc(${minHeight} + 2.5rem)` }} />}>
          <RichTextEditor
            value={value}
            onChange={onChange}
            onBlur={onBlur}
            placeholder={placeholder}
            readOnly={readOnly}
            labelId={labelId}
            describedBy={describedBy}
            invalid={Boolean(error)}
          />
        </Suspense>
      </div>
      {error ? <p id={errorId} className="text-sm text-destructive">{error}</p> : null}
    </div>
  );
}
