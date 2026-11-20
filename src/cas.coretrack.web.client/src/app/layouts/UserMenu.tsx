import { useMatch, useNavigate } from "react-router-dom";
import { IconLogout, IconMoon, IconSun, IconX } from "@tabler/icons-react";
import { useAuth, redirectToIdentityServer, type CurrentUser } from "@app/providers/AuthProvider";
import { ROUTES } from "@app/routes/routes.config";
import { useTheme } from "@shared/lib/theme";
import { clearToken } from "@shared/lib/storage";
import {
  PREVIEW_CODES,
  PREVIEW_OPTION_LABELS,
  isPreviewCode,
  useSwitchPreview,
} from "@shared/coretrack/lib/preview";
import { Avatar, AvatarFallback } from "@shared/components/ui/avatar";
import { Button } from "@shared/components/ui/button";
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuGroup,
  DropdownMenuItem,
  DropdownMenuLabel,
  DropdownMenuRadioGroup,
  DropdownMenuRadioItem,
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
 * The effective role's display name (the previewed role's during a preview, as the server
 * sends it); falls back to the effective codes, "HR_PERSONNEL" -> "Hr Personnel".
 */
function roleLabel(user: CurrentUser | undefined): string {
  if (!user) return "—";
  if (user.accessType) return user.accessType;
  const fromCodes = user.accessTypes
    .map((code) => code.toLowerCase().replace(/_/g, " ").replace(/\b\w/g, (c) => c.toUpperCase()))
    .join(", ");
  return fromCodes || "—";
}

/**
 * Signing out clears the local token and hands off to the identity server
 * (which also ends any preview), mirroring what httpClient already does on a 401.
 */
function signOut(): void {
  clearToken();
  redirectToIdentityServer();
}

/** The prototype's pill selection rule, for the Portal | Executive switch. */
const VIEW_PILL =
  "flex-1 justify-center rounded-full border border-transparent px-3 pr-3 *:data-[slot=dropdown-menu-radio-item-indicator]:hidden data-[state=checked]:border-primary/25 data-[state=checked]:bg-primary/10 data-[state=checked]:font-medium data-[state=checked]:text-primary dark:data-[state=checked]:border-sidebar-primary/30 dark:data-[state=checked]:bg-sidebar-primary/10 dark:data-[state=checked]:text-sidebar-primary";

export function UserMenu() {
  const { user, preview, canPreview } = useAuth();
  const { theme, toggleTheme } = useTheme();
  const navigate = useNavigate();
  const switchPreview = useSwitchPreview(ROUTES.dashboard);
  const view = useMatch({ path: ROUTES.executive, end: false }) ? "executive" : "portal";
  const role = roleLabel(user);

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
          <Button
            variant="ghost"
            className="h-9 gap-2 px-2"
            aria-label={`Profile menu: ${user?.fullName ?? "user"}, ${role}`}
          >
            <Avatar className="size-7">
              <AvatarFallback className="text-xs">{initialsFrom(user?.fullName)}</AvatarFallback>
            </Avatar>
            <span className="hidden text-left sm:block">
              <span className="block text-sm leading-tight font-medium">
                {user?.fullName ?? "—"}
              </span>
              <span className="block text-xs leading-tight text-muted-foreground">{role}</span>
            </span>
          </Button>
        </DropdownMenuTrigger>
        <DropdownMenuContent align="end" className="w-64">
          <DropdownMenuLabel className="font-normal">
            <span className="block text-sm font-medium text-foreground">{user?.fullName ?? "—"}</span>
            <span className="block truncate text-xs text-muted-foreground">
              {user?.email ?? "—"}
            </span>
            <span className="mt-1.5 block text-xs text-muted-foreground">
              {preview ? "Previewing as " : "Role: "}
              <span className="font-medium text-foreground">{role}</span>
            </span>
          </DropdownMenuLabel>
          <DropdownMenuSeparator />

          <DropdownMenuLabel className="pb-0 text-xs text-muted-foreground">View</DropdownMenuLabel>
          <DropdownMenuRadioGroup
            value={view}
            onValueChange={(next) => navigate(next === "executive" ? ROUTES.executive : ROUTES.dashboard)}
            className="flex gap-1 p-1"
          >
            <DropdownMenuRadioItem value="portal" className={VIEW_PILL}>
              Portal
            </DropdownMenuRadioItem>
            <DropdownMenuRadioItem value="executive" className={VIEW_PILL}>
              Executive
            </DropdownMenuRadioItem>
          </DropdownMenuRadioGroup>

          {/* Admin only (the server's real access types); the server ignores the header
              from anyone else, so this only avoids offering a dead option. */}
          {canPreview && (
            <>
              <DropdownMenuSeparator />
              <DropdownMenuRadioGroup
                value={preview ?? ""}
                onValueChange={(next) => {
                  if (isPreviewCode(next)) switchPreview(next);
                }}
              >
                {PREVIEW_CODES.map((code) => (
                  <DropdownMenuRadioItem key={code} value={code}>
                    {PREVIEW_OPTION_LABELS[code]}
                  </DropdownMenuRadioItem>
                ))}
              </DropdownMenuRadioGroup>
              {preview && (
                <DropdownMenuGroup>
                  <DropdownMenuItem onSelect={() => switchPreview(null)}>
                    <IconX />
                    Exit preview
                  </DropdownMenuItem>
                </DropdownMenuGroup>
              )}
            </>
          )}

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
