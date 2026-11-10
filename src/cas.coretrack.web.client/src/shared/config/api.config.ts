export const API_BASE_URL = import.meta.env.VITE_API_URL ?? "";
export const IDENTITY_URL = import.meta.env.VITE_IDENTITY_URL ?? "";

export const API_ROUTES = {
  health: "/api/health",
  auth: {
    verifyToken: "/api/authentication/verify_token",
    userMenus: "/api/authentication/user_menus",
    userMenuPaths: "/api/authentication/user_menu_paths",
  },
} as const;
