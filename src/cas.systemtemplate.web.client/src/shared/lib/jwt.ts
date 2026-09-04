export interface TokenClaims {
  user_id?: string;
  email?: string;
  /** Comma-separated — the server splits on "," in CurrentUser.cs. */
  permissions?: string;
  exp?: number;
}

/** Decodes without verifying. Signature verification is the server's job;
 *  the client only reads claims to decide what to render. */
export function decodeToken(token: string): TokenClaims | null {
  try {
    const payload = token.split(".")[1];
    if (!payload) return null;
    const base64 = payload.replace(/-/g, "+").replace(/_/g, "/");
    const json = decodeURIComponent(
      atob(base64)
        .split("")
        .map((c) => `%${`00${c.charCodeAt(0).toString(16)}`.slice(-2)}`)
        .join(""),
    );
    return JSON.parse(json) as TokenClaims;
  } catch {
    return null;
  }
}

export function isTokenValid(token: string | null): boolean {
  if (!token) return false;
  const claims = decodeToken(token);
  if (!claims?.exp) return false;
  return claims.exp * 1000 > Date.now();
}

export function permissionsFrom(token: string | null): string[] {
  if (!token) return [];
  const raw = decodeToken(token)?.permissions;
  if (!raw) return [];
  return raw
    .split(",")
    .map((entry) => entry.trim())
    .filter(Boolean);
}
