import { lazy, Suspense, useId, useState, type ReactNode, type Ref } from "react";
import { Skeleton } from "@shared/components/ui/skeleton";
import type {
  RichTextFeatures, RichTextFieldHandle, RichTextImageMessages, RichTextLimits,
} from "@shared/coretrack/lib/richText";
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
  /** Shows the required asterisk after the label and sets aria-required. Default false. */
  required?: boolean;
  /** Locked or view-only record: shows the text, no toolbar. */
  readOnly?: boolean;
  /** Inline error, e.g. from yup or applyServerErrors. */
  error?: string;
  /** Editing area height. Default "8rem". */
  minHeight?: string;
  className?: string;
  /** Opt-in tables and images. Default `{}`: today's minimal toolbar. */
  features?: RichTextFeatures;
  /** The module's limits (e.g. Scorecard's). Needed only when `features.images` is on. */
  limits?: RichTextLimits;
  /**
   * The messages for a refused image, normally the module's server wording (e.g. Scorecard's). Default:
   * neutral wording built from `limits` ("This field can hold at most 6 images.").
   */
  imageMessages?: RichTextImageMessages;
  /**
   * Optional: `focus()` focuses the editable area. Pass react-hook-form's `field.ref` so a failed submit
   * focuses the editor, as it does a plain input.
   */
  ref?: Ref<RichTextFieldHandle>;
  /**
   * Report only the user's own edits. Quill re-emits a loaded value in its own HTML; a saved value that
   * does not round-trip exactly (legacy plain text, other spacing) would otherwise change the form value
   * on load and mark an untouched edit form dirty. Default false: the form takes Quill's HTML at once.
   */
  ignoreLoadChanges?: boolean;
}

const NO_FEATURES: RichTextFeatures = {};

/**
 * D4 rich text: the old portal's editor (react-quill-new) with a minimal toolbar (bold,
 * italic, underline, lists, link). Value in, HTML out. `features` adds tables (Excel paste, "Insert
 * table") and images (paste, drop, "Insert image"; shrunk in the browser, refused over `limits` with a
 * message under the editor).
 *
 * HTML is sanitised on the server on save (module plans add the server sanitiser). Show a saved value
 * with `RichTextView`, which sanitises it again; never set it with dangerouslySetInnerHTML directly.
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
 *       ref={field.ref}
 *       error={fieldState.error?.message}
 *     />
 *   )}
 * />
 */
export function RichTextField({
  label, value, onChange, onBlur, description, placeholder, required = false, readOnly = false, error,
  minHeight = "8rem", className, features = NO_FEATURES, limits, imageMessages, ref, ignoreLoadChanges = false,
}: RichTextFieldProps) {
  const baseId = useId();
  const labelId = `${baseId}-label`;
  const descriptionId = description ? `${baseId}-description` : "";
  const errorId = error ? `${baseId}-error` : "";
  const noticeId = `${baseId}-notice`;
  // An image the editor refused (too many, wrong type, too large); cleared on the next attempt.
  const [notice, setNotice] = useState<string | null>(null);
  const describedBy = [descriptionId, errorId, notice ? noticeId : ""].filter(Boolean).join(" ") || undefined;

  return (
    <div className={cn("min-w-0 space-y-1.5", className)}>
      <p id={labelId} className="text-sm font-medium">
        {label}
        {required ? <span aria-hidden className="ml-2 text-destructive">*</span> : null}
      </p>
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
            required={required}
            readOnly={readOnly}
            labelId={labelId}
            describedBy={describedBy}
            invalid={Boolean(error)}
            features={features}
            limits={limits}
            imageMessages={imageMessages}
            onNotice={setNotice}
            ref={ref}
            ignoreLoadChanges={ignoreLoadChanges}
          />
        </Suspense>
      </div>
      {notice ? <p id={noticeId} role="alert" className="text-sm text-destructive">{notice}</p> : null}
      {error ? <p id={errorId} role="alert" className="text-sm text-destructive">{error}</p> : null}
    </div>
  );
}
