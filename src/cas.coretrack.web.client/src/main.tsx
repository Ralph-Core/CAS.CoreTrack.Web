import React from "react";
import ReactDOM from "react-dom/client";
import App from "./App";
import { applyTheme, readTheme } from "@shared/lib/theme";
import { devAutoLogin } from "@shared/lib/devAutoLogin";
// The app font is imported here, not with @import in index.css: inlined into index.css its
// relative url(./files/*.woff2) no longer resolves, so the build ships no font files.
import "@fontsource-variable/albert-sans";
import "./index.css";

// index.html applies the stored theme before first paint; this reconciles the
// class in case that inline script did not run.
applyTheme(readTheme());

/**
 * Removes a service worker left registered by a previous run with mocks ON.
 *
 * A service worker outlives the page that registered it: turning VITE_ENABLE_MOCKS off
 * stops `enableMocking` from starting MSW, but the already-installed worker keeps
 * intercepting every request in its scope. With no handlers registered it answers none
 * of them, so real API calls die inside the worker and surface in DevTools as
 * "(canceled)" with nothing reaching the server — a failure that looks like a network
 * or auth bug and survives restarting Vite, because the worker lives in the browser.
 */
async function removeStaleMockWorker() {
  if (!import.meta.env.DEV || import.meta.env.VITE_ENABLE_MOCKS === "true") return;
  if (!("serviceWorker" in navigator)) return;

  try {
    const registrations = await navigator.serviceWorker.getRegistrations();
    const stale = registrations.filter((registration) =>
      registration.active?.scriptURL.includes("mockServiceWorker.js"),
    );
    if (stale.length === 0) return;

    await Promise.all(stale.map((registration) => registration.unregister()));
    // The unregistered worker still controls this page until it is reloaded; requests
    // made before that reload would still be intercepted.
    console.warn(
      "[mocks] Removed a mock service worker left over from a previous run with mocks enabled. Reloading so real API calls are not intercepted.",
    );
    window.location.reload();
  } catch (error) {
    console.warn("[mocks] Could not check for a stale mock service worker:", error);
  }
}

async function enableMocking() {
  // Mocks run only in development and only when explicitly switched on,
  // so a production build never ships a fake API.
  if (!import.meta.env.DEV || import.meta.env.VITE_ENABLE_MOCKS !== "true") return;

  const { worker } = await import("./mocks/browser");
  const { MOCK_TOKEN, isStaleFixtureToken } = await import("./mocks/fixtures");
  const { getToken, setToken } = await import("@shared/lib/storage");
  // Seed the token when none is present, or when the stored one is a fixture token
  // left over from a different VITE_MOCK_ROLE — otherwise switching that variable
  // would appear to do nothing. An externally-set real token (or one you've
  // deliberately corrupted/expired to test the signed-out path) is never clobbered:
  // isStaleFixtureToken only ever reports true for a token this file's fixtures
  // issued. Note: an absent token is still re-seeded here by design, so clearing it
  // and reloading does NOT demonstrate the signed-out path — that requires a
  // present-but-invalid/expired token, or running with VITE_ENABLE_MOCKS unset.
  const existingToken = getToken();
  if (!existingToken || isStaleFixtureToken(existingToken)) setToken(MOCK_TOKEN);
  await worker.start({
    // "warn", not "bypass": the mocks are this template's verification substrate, so a
    // request with no handler silently reaching the network is the failure mode most
    // worth surfacing. It logs and still lets the request through.
    onUnhandledRequest: "warn",
    // The site is served under vite.config.ts's `base` (e.g. /cas/coretrack/),
    // so public/mockServiceWorker.js lives there too, not at the domain root where
    // msw's default lookup expects it.
    serviceWorker: { url: `${import.meta.env.BASE_URL}mockServiceWorker.js` },
  });
}

// Both steps must settle BEFORE the first render: `AuthProvider` reads the token once,
// at mount, and `AuthGuard` redirects to the identity server when it finds none. A token
// that arrives after mount would land too late to prevent that bounce.
void removeStaleMockWorker()
  .then(enableMocking)
  .then(devAutoLogin)
  .then(() => {
    ReactDOM.createRoot(document.getElementById("root")!).render(
      <React.StrictMode>
        <App />
      </React.StrictMode>,
    );
  });
