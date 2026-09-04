/// <reference types="vite/client" />

interface ImportMetaEnv {
  readonly VITE_API_URL: string;
  readonly VITE_IDENTITY_URL: string;
  readonly VITE_ENABLE_MOCKS: string;
  /** "readonly" seeds the reduced-permission fixture token; anything else, the full one. */
  readonly VITE_MOCK_ROLE: string;
}

interface ImportMeta {
  readonly env: ImportMetaEnv;
}
