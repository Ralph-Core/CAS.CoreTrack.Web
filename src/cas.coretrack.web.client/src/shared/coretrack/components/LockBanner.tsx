import type { ReactNode } from "react";
import { IconLock } from "@tabler/icons-react";
import { cn } from "@shared/lib/cn";

export interface LockBannerProps {
  /** Default explains that the employee's signature locked the record. */
  children?: ReactNode;
  className?: string;
}

/**
 * Shown on a record once it is acknowledged: the fields below are read-only.
 * Neutral surface; red is only the icon.
 */
export function LockBanner({ children, className }: LockBannerProps) {
  return (
    <div
      role="status"
      className={cn(
        "flex items-start gap-3 rounded-lg border border-border bg-muted px-4 py-3 text-sm",
        className,
      )}
    >
      <IconLock aria-hidden className="mt-0.5 size-4 shrink-0 text-primary" />
      <div className="min-w-0">
        {children ?? (
          <>
            <span className="font-semibold">This record is locked.</span>{" "}
            <span className="text-muted-foreground">
              The employee has signed it, so it can no longer be edited.
            </span>
          </>
        )}
      </div>
    </div>
  );
}
