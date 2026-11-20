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
  /** Applied to the wordmark block only, e.g. to hide it in the collapsed sidebar rail. */
  wordmarkClassName?: string;
  className?: string;
}

/**
 * The CORE spiral next to "CORETRACK" (prototype §1): Playfair Display 600, no divider,
 * "CORE" in brand red and "TRACK" in the text colour, a small-caps subtitle underneath.
 *
 * Red comes from the sidebar's primary token (the trademark red in light, a lighter red
 * in dark so it keeps its contrast), and only the mark and four letters use it.
 */
export function CoreTrackLockup({
  placement = "sidebar",
  subtitle = "Operations portal",
  wordmarkClassName,
  className,
}: CoreTrackLockupProps) {
  return (
    <div className={cn("flex min-w-0 items-center gap-2.5", className)}>
      <CoreMark decorative className={cn("shrink-0 text-sidebar-primary", MARK_SIZES[placement])} />
      <span className={cn("flex min-w-0 flex-col", wordmarkClassName)}>
        <span className="font-display text-xl leading-none font-semibold tracking-tight">
          <span className="text-sidebar-primary">CORE</span>
          <span className="text-foreground">TRACK</span>
        </span>
        <span className="mt-1 truncate text-xs leading-none font-medium tracking-wide text-muted-foreground [font-variant-caps:all-small-caps]">
          {subtitle}
        </span>
      </span>
    </div>
  );
}
