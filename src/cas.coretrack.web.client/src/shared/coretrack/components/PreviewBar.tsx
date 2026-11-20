import { IconEye, IconX } from "@tabler/icons-react";
import { Button } from "@shared/components/ui/button";
import { PREVIEW_ROLE_LABELS, type PreviewCode } from "@shared/coretrack/lib/preview";

interface PreviewBarProps {
  preview: PreviewCode;
  onExit: () => void;
}

/**
 * Shown on every page while an Admin previews another role. Inverted from the page
 * (dark on light, light on dark) so it cannot be mistaken for content; red is only the
 * icon. Sticky, so it stays in view however far the page scrolls.
 */
export function PreviewBar({ preview, onExit }: PreviewBarProps) {
  return (
    <section
      aria-label="Role preview"
      className="sticky top-0 z-20 flex flex-wrap items-center gap-x-3 gap-y-2 bg-foreground px-4 py-2 text-sm text-background"
    >
      <IconEye aria-hidden className="size-4 shrink-0 text-sidebar-primary" />
      <p className="min-w-0 flex-1">
        <span className="font-semibold">Previewing as {PREVIEW_ROLE_LABELS[preview]}.</span>{" "}
        <span className="opacity-80">Read-only: changes are blocked while you preview.</span>
      </p>
      <Button size="sm" variant="secondary" onClick={onExit}>
        <IconX />
        Exit preview
      </Button>
    </section>
  );
}
