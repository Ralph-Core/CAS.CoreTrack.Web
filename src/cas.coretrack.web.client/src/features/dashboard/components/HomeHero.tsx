import type { AwaitingHeadline } from "@features/dashboard/lib/homeView";

interface HomeHeroProps {
  /** Already formatted by `greeting`, e.g. "Hi, Ralph! 👋". */
  title: string;
  headline: AwaitingHeadline;
  /** The CoreTrack mascot artwork; nothing renders in its place until it is supplied. */
  mascotSrc?: string;
}

/** The greeting card at the top of Home: light red tint, optional mascot, bold awaiting count. */
export function HomeHero({ title, headline, mascotSrc }: HomeHeroProps) {
  return (
    <section
      aria-labelledby="home-greeting"
      className="flex items-center gap-6 rounded-xl bg-linear-to-r from-primary/10 via-primary/5 to-card px-5 py-6 ring-1 ring-primary/15 sm:px-8 dark:from-sidebar-primary/15 dark:via-sidebar-primary/5 dark:ring-sidebar-primary/20"
    >
      {mascotSrc ? <img src={mascotSrc} alt="" className="hidden h-24 w-auto shrink-0 sm:block" /> : null}
      <div className="min-w-0 space-y-1">
        <h1 id="home-greeting" className="text-2xl font-semibold tracking-tight break-words">
          {title}
        </h1>
        <p className="text-base text-muted-foreground">
          {headline.lead}
          {headline.bold ? <strong className="font-semibold text-foreground">{headline.bold}</strong> : null}
          {headline.tail}
        </p>
      </div>
    </section>
  );
}
