import { createContext, useContext, useEffect, useMemo, type ReactNode } from "react";
import { useQuery } from "@tanstack/react-query";
import { request } from "@shared/api/httpClient";
import { API_ROUTES, IDENTITY_URL } from "@shared/config/api.config";
import { getToken } from "@shared/lib/storage";
import { isTokenValid } from "@shared/lib/jwt";
import {
  forgetPreview,
  isPreviewCode,
  usePreviewChoice,
  writePreview,
  type PreviewCode,
} from "@shared/coretrack/lib/preview";

export interface CurrentUser {
  userId: number;
  referenceId: number;
  firstName?: string | null;
  lastName?: string | null;
  email: string;
  fullName: string;
  /** Null when the view's LEFT JOIN finds no employee/client record for the user. */
  departmentId: number | null;
  /** Effective access-type codes (e.g. "ADMIN"); the previewed type's code during a preview. */
  accessTypes: string[];
  userAccessId: number;
  /** Display name of the highest-ranked effective type; the previewed role's during a preview. */
  accessType: string;
  /** Resolved server-side from this application's own tables, not from the token. */
  permissions: string[];
  /** The Admin preview the server honoured for this request, or null. Always present. */
  preview: PreviewCode | null;
  /** True when the caller's REAL access types include ADMIN; stays true during a preview. */
  canPreview: boolean;
}

interface AuthContextValue {
  user: CurrentUser | undefined;
  permissions: string[];
  /** Effective access-type codes. Task 10's AccessTypeGuard builds on these. */
  accessTypes: string[];
  /** Server-confirmed preview, or null. */
  preview: PreviewCode | null;
  canPreview: boolean;
  isAuthenticated: boolean;
  isLoading: boolean;
}

const AuthContext = createContext<AuthContextValue | undefined>(undefined);

export function AuthProvider({ children }: { children: ReactNode }) {
  const token = getToken();
  const tokenValid = isTokenValid(token);
  // Keyed by the preview so switching re-runs verify_token with the header (see useSwitchPreview).
  const previewChoice = usePreviewChoice();

  const { data: user, isLoading } = useQuery({
    queryKey: ["auth", "verify", previewChoice],
    queryFn: () => request<CurrentUser>({ url: API_ROUTES.auth.verifyToken, method: "GET" }),
    enabled: tokenValid,
    retry: false,
    staleTime: Infinity,
  });

  const serverPreview = isPreviewCode(user?.preview) ? user.preview : null;

  // The server ignored the header (not an Admin, or the grant changed): drop the stored
  // choice so the client stops sending it and stops showing a preview bar. The data just
  // fetched is the caller's own, so nothing cached needs clearing.
  useEffect(() => {
    if (user && previewChoice !== null && serverPreview === null) writePreview(null);
  }, [user, previewChoice, serverPreview]);

  const value = useMemo<AuthContextValue>(
    () => ({
      user,
      // From the verify_token payload, not the token's claims: permissions live in this
      // application's database, so a grant applies on the next load without the super
      // application having to reissue anything.
      permissions: user?.permissions ?? [],
      accessTypes: user?.accessTypes ?? [],
      preview: serverPreview,
      canPreview: user?.canPreview === true,
      isAuthenticated: tokenValid && user !== undefined,
      isLoading: tokenValid && isLoading,
    }),
    [user, serverPreview, tokenValid, isLoading],
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

// The provider and its hook are deliberately colocated — react-refresh's
// only-export-components rule wants a file to export components only, but
// splitting the hook into its own file would separate it from the context it
// closes over for no reader benefit.
// eslint-disable-next-line react-refresh/only-export-components
export function useAuth(): AuthContextValue {
  const context = useContext(AuthContext);
  if (!context) throw new Error("useAuth must be used inside <AuthProvider>.");
  return context;
}

/** Every sign-in hand-off ends any preview: the next session may be someone else's. */
// eslint-disable-next-line react-refresh/only-export-components
export function redirectToIdentityServer(): void {
  forgetPreview();
  if (IDENTITY_URL) window.location.href = IDENTITY_URL;
}
