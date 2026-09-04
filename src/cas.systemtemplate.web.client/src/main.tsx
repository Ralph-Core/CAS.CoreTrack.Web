import React from "react";
import ReactDOM from "react-dom/client";
import App from "./App";
import "./index.css";

async function enableMocking() {
  // Mocks run only in development and only when explicitly switched on,
  // so a production build never ships a fake API.
  if (!import.meta.env.DEV || import.meta.env.VITE_ENABLE_MOCKS !== "true") return;

  const { worker } = await import("./mocks/browser");
  const { MOCK_TOKEN } = await import("./mocks/fixtures");
  const { getToken, setToken } = await import("@shared/lib/storage");
  // Only seed the token when none is present, so an externally-set real token
  // (or one you've deliberately corrupted/expired to test the signed-out path)
  // is never clobbered on reload. Note: an absent token is still re-seeded here
  // by design, so clearing it and reloading does NOT demonstrate the signed-out
  // path — that requires a present-but-invalid/expired token, or running with
  // VITE_ENABLE_MOCKS unset.
  if (!getToken()) setToken(MOCK_TOKEN);
  await worker.start({
    onUnhandledRequest: "bypass",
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
