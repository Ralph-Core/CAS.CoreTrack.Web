import React from "react";
import ReactDOM from "react-dom/client";
import App from "./App";
import { applyTheme, readTheme } from "@shared/lib/theme";
import "./index.css";

// index.html applies the stored theme before first paint; this reconciles the
// class in case that inline script did not run.
applyTheme(readTheme());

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
    // The site is served under vite.config.ts's `base` (e.g. /cas/systemtemplate/),
    // so public/mockServiceWorker.js lives there too, not at the domain root where
    // msw's default lookup expects it.
    serviceWorker: { url: `${import.meta.env.BASE_URL}mockServiceWorker.js` },
  });
}

void enableMocking().then(() => {
  ReactDOM.createRoot(document.getElementById("root")!).render(
    <React.StrictMode>
      <App />
    </React.StrictMode>,
  );
});
