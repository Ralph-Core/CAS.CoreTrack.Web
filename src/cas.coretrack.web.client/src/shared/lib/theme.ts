import { useCallback, useEffect, useSyncExternalStore } from "react";

const STORAGE_KEY = "theme";
export type Theme = "light" | "dark";

/**
 * Theme lives in localStorage and on the <html> class, not in React state.
 *
 * The class has to be applied before first paint (see index.html) or the page
 * flashes light before switching, so localStorage is the source of truth and
 * React subscribes to it rather than owning it. Defaults to light: the choice
 * is explicit, so prefers-color-scheme is deliberately not consulted.
 */
const listeners = new Set<() => void>();

function subscribe(listener: () => void): () => void {
  listeners.add(listener);
  // Another tab changing the theme fires "storage" here, keeping tabs in sync.
  window.addEventListener("storage", listener);
  return () => {
    listeners.delete(listener);
    window.removeEventListener("storage", listener);
  };
}

export function readTheme(): Theme {
  try {
    return localStorage.getItem(STORAGE_KEY) === "dark" ? "dark" : "light";
  } catch {
    // Private-browsing modes can throw on access rather than return null.
    return "light";
  }
}

export function applyTheme(theme: Theme): void {
  document.documentElement.classList.toggle("dark", theme === "dark");
}

export function setTheme(theme: Theme): void {
  try {
    localStorage.setItem(STORAGE_KEY, theme);
  } catch {
    /* storage unavailable; the choice lasts for this page only */
  }
  applyTheme(theme);
  for (const listener of listeners) listener();
}

export function useTheme(): { theme: Theme; toggleTheme: () => void } {
  const theme = useSyncExternalStore(subscribe, readTheme, () => "light" as Theme);
  const toggleTheme = useCallback(() => {
    setTheme(readTheme() === "dark" ? "light" : "dark");
  }, []);
  return { theme, toggleTheme };
}

/** Fields where a bare letter is text the user is typing, not a command. */
function isTyping(target: EventTarget | null): boolean {
  if (!(target instanceof HTMLElement)) return false;
  if (target.isContentEditable) return true;
  return ["INPUT", "TEXTAREA", "SELECT"].includes(target.tagName);
}

/**
 * Binds "D" to the theme toggle, app-wide.
 *
 * The key is bare, so the handler stands down while the user is typing —
 * otherwise searching for "Hardware" would flip the theme twice. Modifier
 * combinations are ignored too, leaving Ctrl+D (bookmark) and the like to the
 * browser; only an unmodified press toggles.
 */
export function useThemeShortcut(): void {
  useEffect(() => {
    function onKeyDown(event: KeyboardEvent): void {
      if (event.key !== "d" && event.key !== "D") return;
      if (event.ctrlKey || event.metaKey || event.altKey) return;
      if (event.repeat || isTyping(event.target)) return;
      event.preventDefault();
      setTheme(readTheme() === "dark" ? "light" : "dark");
    }

    window.addEventListener("keydown", onKeyDown);
    return () => window.removeEventListener("keydown", onKeyDown);
  }, []);
}
