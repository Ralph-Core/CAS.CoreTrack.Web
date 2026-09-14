import { getToken, setToken } from "@shared/lib/storage";
import { isTokenValid } from "@shared/lib/jwt";

/** The super_application authentication endpoint's response envelope. */
interface AuthRequestResponse {
  success?: boolean;
  responseText?: string;
  responseDto?: {
    token?: string | null;
    loginUrl?: string | null;
    homeUrl?: string | null;
    logoutUrl?: string | null;
  } | null;
  passwordStatus?: boolean;
}

/**
 * Development-only convenience: exchange credentials from `.env.development.local` for a
 * real token, so `npm run dev` against the real API does not bounce to the sign-in page
 * on every fresh browser profile.
 *
 * This is deliberately NOT a general auth path. The real sign-in flow is the identity
 * redirect in `AuthProvider.redirectToIdentityServer`; this only pre-seeds the token that
 * flow would otherwise have produced.
 *
 * Safety: every caller-visible effect is behind `import.meta.env.DEV`, which Vite
 * statically replaces with `false` in a production build — so this function's body is
 * dead code that gets tree-shaken out of `npm run build`, even if the VITE_DEV_*
 * variables leak into the build environment.
 */
export async function devAutoLogin(): Promise<void> {
  if (!import.meta.env.DEV) return;
  if (import.meta.env.VITE_DEV_AUTO_LOGIN !== "true") return;

  // Mocks seed their own fixture token in `main.tsx`. Reaching past MSW to a real
  // identity server while mocking would both defeat the point of mocking and race
  // that seeding, so auto-login stands down rather than fighting it.
  if (import.meta.env.VITE_ENABLE_MOCKS === "true") {
    console.warn(
      "[dev-auto-login] Skipped: VITE_ENABLE_MOCKS is true. Auto-login only applies when running against the real API.",
    );
    return;
  }

  // A usable token is already present — re-logging in on every reload would spend a
  // round trip to say nothing. An expired or malformed one falls through and is replaced.
  if (isTokenValid(getToken())) return;

  const loginUrl = import.meta.env.VITE_DEV_LOGIN_URL;
  const userEmail = import.meta.env.VITE_DEV_IDENTIFIER;
  const password = import.meta.env.VITE_DEV_PASSWORD;

  // Named individually rather than as one list: reporting every required variable when
  // only one is blank reads as "none of these are set" and sends you looking for a
  // problem in the whole file instead of the one empty line.
  const missing = [
    !loginUrl && "VITE_DEV_LOGIN_URL",
    !userEmail && "VITE_DEV_IDENTIFIER",
    !password && "VITE_DEV_PASSWORD",
  ].filter((name): name is string => typeof name === "string");

  if (missing.length > 0) {
    console.warn(
      `[dev-auto-login] Skipped: ${missing.join(", ")} ${missing.length === 1 ? "is" : "are"} empty in .env.development.local.`,
    );
    return;
  }

  // Form-encoded, not JSON. This endpoint's model binder does not read a JSON body: it
  // answers every JSON shape with "The UserEmail field is required", which reads like a
  // casing problem but is a content-type one.
  const form = new URLSearchParams({ UserEmail: userEmail, Password: password });

  try {
    const response = await fetch(loginUrl, {
      method: "POST",
      headers: { "Content-Type": "application/x-www-form-urlencoded" },
      body: form,
    });

    // The envelope, not the status code, decides whether this worked: this endpoint has
    // been observed answering a rejected credential with both 200 and 401, always with
    // the same `success: false` body. Reading the body first means a wrong password
    // reports its actual reason either way, instead of a bare status line.
    const body = (await response.json().catch(() => null)) as AuthRequestResponse | null;

    if (body === null) {
      // No JSON at all — a proxy or gateway error rather than anything this endpoint said.
      console.warn(
        `[dev-auto-login] Request failed (${response.status} ${response.statusText}) with no JSON body.` +
          (response.status === 502
            ? " A 502 here is the dev proxy failing to reach the identity host; retrying usually clears it."
            : ""),
      );
      return;
    }

    if (!body.success) {
      console.warn(
        `[dev-auto-login] Sign-in refused: ${body.responseText ?? "no reason given"}`,
      );
      return;
    }

    const token = body.responseDto?.token;
    if (!token) {
      console.warn("[dev-auto-login] Sign-in succeeded but returned no token.");
      return;
    }

    setToken(token);
    console.info("[dev-auto-login] Signed in as", userEmail);
  } catch (error) {
    // A dev convenience must never prevent the app from booting. Failing here just
    // means the app starts signed-out and redirects, exactly as it would without this.
    console.warn("[dev-auto-login] Could not reach the identity server:", error);
  }
}
