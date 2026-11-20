/**
 * The prototype's one selection style: pill shape; the selected item gets a light red
 * tint, red text and a faint red outline. Same tokens as the sidebar and profile menu.
 *
 * The selected look keys off a `data-selected` attribute, so the element keeps its own
 * ARIA state (`aria-pressed`, `aria-checked`) and sets `data-selected={selected || undefined}`.
 */
export const PILL_CLASS =
  "inline-flex h-8 items-center justify-center gap-1.5 rounded-full border border-border bg-background px-3 text-sm whitespace-nowrap transition-colors outline-none hover:bg-muted focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/50 disabled:pointer-events-none disabled:opacity-50";

/** Tint, text and outline for a selected pill or tile. */
export const SELECTED_CLASS =
  "data-selected:border-primary/25 data-selected:bg-primary/10 data-selected:font-medium data-selected:text-primary data-selected:hover:bg-primary/15 dark:data-selected:border-sidebar-primary/30 dark:data-selected:bg-sidebar-primary/10 dark:data-selected:text-sidebar-primary";
