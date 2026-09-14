import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";
import path from "path";
import { createRequire } from "node:module";

// Read at config time so the footer shows one version, from one place.
const { version } = createRequire(import.meta.url)("./package.json") as { version: string };

export default defineConfig({
  plugins: [react()],
  base: "/cas/systemtemplate/",
  define: {
    __APP_VERSION__: JSON.stringify(version),
  },
  resolve: {
    alias: {
      "@": path.resolve(__dirname, "src"),
      "@app": path.resolve(__dirname, "src/app"),
      "@features": path.resolve(__dirname, "src/features"),
      "@shared": path.resolve(__dirname, "src/shared"),
    },
  },
  server: {
    port: 5173,
    proxy: {
      // Development-only, and paired with VITE_DEV_LOGIN_URL in .env.development.local.
      // Routing the sign-in POST through the dev server keeps it same-origin, so it does
      // not depend on the remote host's CORS policy staying permissive. Declared before
      // "/api" because these keys are matched in insertion order and "/api" would
      // otherwise swallow this prefix.
      "/identity-api": {
        target: "https://system.onecoredevit.com",
        changeOrigin: true,
        rewrite: (requestPath) =>
          requestPath.replace(/^\/identity-api/, "/cas/services/super_application"),
      },
      "/api": {
        target: "https://localhost:7013",
        changeOrigin: true,
        secure: false, // the .NET dev server uses a self-signed certificate
      },
    },
  },
});
