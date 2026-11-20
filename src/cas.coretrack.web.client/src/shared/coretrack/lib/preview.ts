import { useCallback, useSyncExternalStore } from "react";
import { useQueryClient } from "@tanstack/react-query";
import { useNavigate } from "react-router-dom";

/**
 * Admin role previews (Preview as Agent / Preview as HR).
 *
 * The choice lives in sessionStorage, so it survives a reload but not a new tab, and the
 * single API client reads it so EVERY request carries the header while a preview is on.
 * The server is the gate: it honours the header only for a caller whose real access types
 * include ADMIN, narrows access to the previewed type, and answers writes with 409
 * "Preview is read-only". Nothing here widens or decides access.
 */

/** Exact, case-sensitive; the server ignores any other value. */
export const PREVIEW_HEADER = "X-CoreTrack-Preview";

export const PREVIEW_CODES = ["AGENT", "HR_PERSONNEL"] as const;
export type PreviewCode = (typeof PREVIEW_CODES)[number];

/** Menu wording from the prototype's profile menu. */
export const PREVIEW_OPTION_LABELS: Record<PreviewCode, string> = {
  AGENT: "Preview as Agent (employee)",
  HR_PERSONNEL: "Preview as HR (view-only)",
};

/** Short role names for the preview bars. */
export const PREVIEW_ROLE_LABELS: Record<PreviewCode, string> = {
  AGENT: "Agent (employee)",
  HR_PERSONNEL: "HR (view-only)",
};

const STORAGE_KEY = "coretrack.preview";

export function isPreviewCode(value: unknown): value is PreviewCode {
  return typeof value === "string" && (PREVIEW_CODES as readonly string[]).includes(value);
}

function loadStored(): PreviewCode | null {
  try {
    const stored = sessionStorage.getItem(STORAGE_KEY);
    return isPreviewCode(stored) ? stored : null;
  } catch {
    // Storage can throw (private modes, blocked cookies); the preview then lasts for this page only.
    return null;
  }
}

/**
 * The in-memory copy is the source of truth for this page; sessionStorage only carries it
 * across a reload. Reading memory keeps the snapshot stable for useSyncExternalStore and
 * keeps previews working when storage throws.
 */
let current: PreviewCode | null = loadStored();
const listeners = new Set<() => void>();

export function readPreview(): PreviewCode | null {
  return current;
}

function store(code: PreviewCode | null): void {
  current = code;
  try {
    if (code) sessionStorage.setItem(STORAGE_KEY, code);
    else sessionStorage.removeItem(STORAGE_KEY);
  } catch {
    /* storage unavailable; memory still holds the choice */
  }
}

export function writePreview(code: PreviewCode | null): void {
  if (code === current) return;
  store(code);
  for (const listener of listeners) listener();
}

/**
 * Ends any preview without re-rendering, for the moment the page is handing off to the
 * identity server (the next session may be someone else's). Safe to call during render,
 * which is where AuthGuard starts that hand-off.
 */
export function forgetPreview(): void {
  store(null);
}

function subscribe(listener: () => void): () => void {
  listeners.add(listener);
  return () => listeners.delete(listener);
}

/** The preview this client is asking for (sent as the header), or null. */
export function usePreviewChoice(): PreviewCode | null {
  return useSyncExternalStore(subscribe, readPreview, () => null);
}

/**
 * True while a preview is on. One helper for hiding write actions; the server's 409 is
 * still the backstop, so a button this misses only fails with the normal error toast.
 */
export function useIsPreviewing(): boolean {
  return usePreviewChoice() !== null;
}

/**
 * Starts, switches or exits a preview.
 *
 * Order matters:
 * 1. Navigate home first, so the page being left does not refetch under the new role.
 * 2. Clear the whole TanStack cache, so no Admin data is shown inside the preview (or the
 *    other way round). Mutations go too.
 * 3. Store the choice. The auth and menu queries are keyed by it, so verify_token and
 *    user_menus re-run with the header; AuthGuard shows "Verifying session…" until the new
 *    access arrives, which also remounts the shell with fresh state.
 */
export function useSwitchPreview(homePath = "/"): (code: PreviewCode | null) => void {
  const queryClient = useQueryClient();
  const navigate = useNavigate();

  return useCallback(
    (code: PreviewCode | null) => {
      if (code === readPreview()) return;
      navigate(homePath);
      queryClient.clear();
      writePreview(code);
    },
    [homePath, navigate, queryClient],
  );
}
