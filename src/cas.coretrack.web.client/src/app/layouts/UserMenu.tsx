import { IconLogout, IconMoon, IconSun } from "@tabler/icons-react";
import { useAuth, redirectToIdentityServer } from "@app/providers/AuthProvider";
import { useTheme } from "@shared/lib/theme";
import { clearToken } from "@shared/lib/storage";
import { Avatar, AvatarFallback } from "@shared/components/ui/avatar";
import { Button } from "@shared/components/ui/button";
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuLabel,
  DropdownMenuSeparator,
  DropdownMenuTrigger,
} from "@shared/components/ui/dropdown-menu";

/** "Template Developer" -> "TD". Falls back to a dash rather than rendering empty. */
function initialsFrom(fullName: string | undefined): string {
  if (!fullName) return "—";
  const parts = fullName.trim().split(/\s+/).slice(0, 2);
  return parts.map((part) => part.charAt(0).toUpperCase()).join("") || "—";
}

/**
 * Signing out clears the local token and hands off to the identity server,
 * mirroring what httpClient already does on a 401. There is no local session
 * to end beyond the token.
 */
function signOut(): void {
  clearToken();
  redirectToIdentityServer();
}

export function UserMenu() {
  const { user } = useAuth();
  const { theme, toggleTheme } = useTheme();

  return (
    <div className="flex items-center gap-1">
      <Button
        variant="ghost"
        size="icon"
        onClick={toggleTheme}
        title="Toggle theme (D)"
        aria-label={
          theme === "dark" ? "Switch to light theme (D)" : "Switch to dark theme (D)"
        }
      >
        {theme === "dark" ? <IconSun /> : <IconMoon />}
      </Button>

      <DropdownMenu>
        <DropdownMenuTrigger asChild>
          <Button variant="ghost" className="h-9 gap-2 px-2">
            <Avatar className="size-7">
              <AvatarFallback className="text-xs">{initialsFrom(user?.fullName)}</AvatarFallback>
            </Avatar>
            <span className="hidden text-left sm:block">
              <span className="block text-sm leading-tight font-medium">
                {user?.fullName ?? "—"}
              </span>
              <span className="block text-xs leading-tight text-muted-foreground">
                {user?.accessType ?? "—"}
              </span>
            </span>
          </Button>
        </DropdownMenuTrigger>
        <DropdownMenuContent align="end" className="w-56">
          <DropdownMenuLabel className="font-normal">
            <span className="block text-sm font-medium">{user?.fullName ?? "—"}</span>
            <span className="block truncate text-xs text-muted-foreground">
              {user?.email ?? "—"}
            </span>
          </DropdownMenuLabel>
          <DropdownMenuSeparator />
          <DropdownMenuItem onSelect={signOut}>
            <IconLogout />
            Sign out
          </DropdownMenuItem>
        </DropdownMenuContent>
      </DropdownMenu>
    </div>
  );
}
