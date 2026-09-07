import * as React from "react";

const MOBILE_BREAKPOINT = 768;
const QUERY = `(max-width: ${MOBILE_BREAKPOINT - 1}px)`;

/**
 * Reads a media query as an external store.
 *
 * shadcn ships this as useState + useEffect, which trips
 * react-hooks/set-state-in-effect and tears during concurrent renders.
 * useSyncExternalStore is what React provides for exactly this shape.
 */
function subscribe(onChange: () => void): () => void {
  const mql = window.matchMedia(QUERY);
  mql.addEventListener("change", onChange);
  return () => mql.removeEventListener("change", onChange);
}

export function useIsMobile(): boolean {
  return React.useSyncExternalStore(
    subscribe,
    () => window.matchMedia(QUERY).matches,
    // Server/prerender has no viewport; assume desktop so the sidebar renders expanded.
    () => false,
  );
}
