import { CoreMark } from "@shared/components/common/CoreMark";
import { cn } from "@shared/lib/cn";

/** Prototype sizes: 34 px in the Portal sidebar, 38 px in the Executive header, 32 px on phones. */
const MARK_SIZES = {
  sidebar: "size-8 md:size-[34px]",
  header: "size-8 md:size-[38px]",
} as const;

interface CoreTrackLockupProps {
  placement?: keyof typeof MARK_SIZES;
  /** Small-caps line under the wordmark. */
  subtitle?: string;
  className?: string;
}

/**
 * The CORE spiral next to "CORETRACK" (prototype §1): the app's sans font at 600, "CORE" in brand
 * red and "TRACK" in the text colour, then a hairline rule and a semibold small-caps subtitle.
 * (The prototype had no rule; Ralph asked for one on 2026-12-11.)
 *
 * Red comes from the sidebar's primary token (the trademark red in light, a lighter red
 * in dark so it keeps its contrast), and only the mark and four letters use it.
 */
export function CoreTrackLockup({
  placement = "sidebar",
  subtitle = "Operations portal",
  className,
}: CoreTrackLockupProps) {
  return (
    <div className={cn("flex min-w-0 items-center gap-2.5", className)}>
      <CoreMark
        decorative
        className={cn("shrink-0 text-sidebar-primary", MARK_SIZES[placement])}
      />
      <span className="flex min-w-0 flex-col">
        <span className="text-l leading-none font-semibold tracking-tight">
          <span className="text-sidebar-primary">CORE</span>
          <span className="text-foreground">TRACK</span>
        </span>
        {/* Stretches to the wider of the two lines (the column's width), so it spans the whole lockup.
            foreground/20 rather than --border, which is too faint to read as a rule at 1 px. my-1 keeps
            the lockup inside the sidebar header's fixed h-14. */}
        <span aria-hidden="true" className="my-1 h-px bg-foreground/20" />
        <span className="truncate text-sm leading-none font-semibold tracking-wide text-muted-foreground [font-variant-caps:all-small-caps]">
          {subtitle}
        </span>
      </span>
    </div>
  );
}
