/// <reference types="vite/client" />

interface ImportMetaEnv {
  readonly VITE_API_URL: string;
  readonly VITE_IDENTITY_URL: string;
  readonly VITE_ENABLE_MOCKS: string;
  /** "readonly" seeds the reduced-permission fixture token; anything else, the full one. */
  readonly VITE_MOCK_ROLE: string;

  // Development-only auto-login. Read solely by `shared/lib/devAutoLogin.ts`, whose
  // whole body sits behind `import.meta.env.DEV` and is stripped from a production build.
  /** "true" exchanges the credentials below for a real token at startup. */
  readonly VITE_DEV_AUTO_LOGIN: string;
  /** Sign-in endpoint; proxied via /identity-api to keep the POST same-origin. */
  readonly VITE_DEV_LOGIN_URL: string;
  /** The `UserEmail` form field. */
  readonly VITE_DEV_IDENTIFIER: string;
  readonly VITE_DEV_PASSWORD: string;
}

interface ImportMeta {
  readonly env: ImportMetaEnv;
}

/** Injected by vite.config.ts from package.json's version. */
declare const __APP_VERSION__: string;
