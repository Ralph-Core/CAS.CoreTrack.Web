/**
 * Documentation links are repo-relative paths, not URLs. They point a developer
 * reading a generated system at its own docs; they are not clickable
 * destinations from a deployed app. Replace them with real URLs if this system
 * publishes its documentation somewhere.
 */
const DOC_LINKS = [
  { label: "Architecture", href: "docs/ARCHITECTURE.md" },
  { label: "Conventions", href: "docs/CONVENTIONS.md" },
  { label: "Adding a module", href: "docs/ADDING-A-MODULE.md" },
];

export function Footer() {
  return (
    <footer className="flex shrink-0 flex-col gap-2 border-t px-6 py-3 text-xs text-muted-foreground sm:flex-row sm:items-center sm:justify-between">
      <span>
        CAS System Template <span className="text-muted-foreground/70">v{__APP_VERSION__}</span>
        {" · "}© {new Date().getFullYear()}
      </span>
      <nav className="flex flex-wrap items-center gap-x-4 gap-y-1">
        {DOC_LINKS.map((link) => (
          <span key={link.href} className="font-mono">
            {link.href}
          </span>
        ))}
      </nav>
    </footer>
  );
}
