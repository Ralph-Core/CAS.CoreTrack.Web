import type { ReactNode } from "react";
import { CoreMark } from "@shared/components/common/CoreMark";

interface StatusScreenProps {
  /** Short machine-ish label above the heading, e.g. "404". */
  code: string;
  icon: ReactNode;
  title: string;
  description: string;
  /** Buttons or links out of the dead end. */
  action?: ReactNode;
  /** Render inside the app shell (no brand header, no full-viewport height). */
  embedded?: boolean;
}

/**
 * Full-screen frame for the routes that are not a page of the app — 404 and
 * the permission denial. These render outside DashboardLayout, so there is no
 * sidebar or header to navigate with: the caller must pass an action, or the
 * user is stuck with the browser's back button.
 */
export function StatusScreen({ code, icon, title, description, action, embedded = false }: StatusScreenProps) {
  return (
    <div
      className={
        embedded
          ? "flex min-h-[60vh] flex-col items-center justify-center gap-6 px-6 py-12 text-center"
          : "flex min-h-svh flex-col items-center justify-center gap-6 bg-gray-50 px-6 py-12 text-center dark:bg-neutral-900"
      }
    >
      {!embedded && (
        <div className="flex items-center gap-2">
          <CoreMark className="size-6 shrink-0 text-[#E82629]" />
          {/* The CoreTrack lockup wording (CoreTrackLockup): "CORE" in the mark's red, then "TRACK". */}
          <span className="font-display text-sm font-semibold tracking-tight">
            <span className="text-[#E82629]">CORE</span>TRACK
          </span>
        </div>
      )}

      <div className="flex flex-col items-center gap-4 rounded-xl bg-card px-8 py-10 ring-1 ring-foreground/10 dark:bg-neutral-800">
        <div className="flex size-12 items-center justify-center rounded-full bg-muted text-muted-foreground [&>svg]:size-6">
          {icon}
        </div>

        <div className="flex flex-col gap-1">
          <span className="text-xs font-medium tracking-widest text-muted-foreground">{code}</span>
          <h1 className="text-2xl font-semibold tracking-tight">{title}</h1>
          {/* max-w keeps the sentence from running the full width of a desktop screen. */}
          <p className="max-w-sm text-sm text-muted-foreground">{description}</p>
        </div>

        {action}
      </div>
    </div>
  );
}
