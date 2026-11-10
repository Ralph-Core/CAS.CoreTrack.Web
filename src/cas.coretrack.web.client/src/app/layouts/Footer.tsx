export function Footer() {
  return (
    <footer className="flex shrink-0 flex-col gap-2 border-t bg-neutral-50 px-6 py-3 text-xs text-muted-foreground sm:flex-row sm:items-center sm:justify-between dark:bg-neutral-900">
      {/* The year stays dynamic so the notice does not go stale on its own. */}
      <span>
        Copyright © {new Date().getFullYear()}. All rights reserved. ONECOREDEV IT®.
        (CORE®)
      </span>
      <span>Powered by: System Development &amp; Integration Team</span>
    </footer>
  );
}
