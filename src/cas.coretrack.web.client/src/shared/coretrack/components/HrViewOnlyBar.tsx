import { IconEye, IconX } from "@tabler/icons-react";
import { Button } from "@shared/components/ui/button";

interface HrViewOnlyBarProps {
  /** Given only while an Admin previews HR; a real HR user has nothing to exit. */
  onExit?: () => void;
}

/**
 * The prototype's blue "HR view-only" bar, for a session whose effective access is HR
 * Personnel only: a real HR user, or an Admin previewing HR (then it also carries
 * "Exit HR preview" and stands in for the generic preview bar).
 *
 * Blue is the prototype's colour for this mode, from Tailwind's palette; the text pairs
 * (blue-950 on blue-50, blue-50 on blue-950) clear WCAG AA.
 */
export function HrViewOnlyBar({ onExit }: HrViewOnlyBarProps) {
  return (
    <section
      aria-label="HR view-only mode"
      className="sticky top-0 z-20 flex flex-wrap items-center gap-x-3 gap-y-2 border-b border-blue-200 bg-blue-50 px-4 py-2 text-sm text-blue-950 dark:border-blue-900 dark:bg-blue-950 dark:text-blue-50"
    >
      <IconEye aria-hidden className="size-4 shrink-0" />
      <p className="min-w-0 flex-1">
        <span className="font-semibold">HR view-only.</span>{" "}
        <span>You can view and download records; you cannot change or sign them.</span>
      </p>
      {onExit && (
        <Button
          size="sm"
          variant="outline"
          onClick={onExit}
          className="border-blue-300 bg-transparent text-blue-950 hover:bg-blue-100 dark:border-blue-800 dark:bg-transparent dark:text-blue-50 dark:hover:bg-blue-900"
        >
          <IconX />
          Exit HR preview
        </Button>
      )}
    </section>
  );
}
