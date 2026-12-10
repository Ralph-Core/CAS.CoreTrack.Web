import { Breadcrumbs } from "@app/layouts/Breadcrumbs";
import { UserMenu } from "@app/layouts/UserMenu";
import { useAuth } from "@app/providers/AuthProvider";
import { ROUTES } from "@app/routes/routes.config";
import { HrViewOnlyBar } from "@shared/coretrack/components/HrViewOnlyBar";
import { PreviewBar } from "@shared/coretrack/components/PreviewBar";
import { useSwitchPreview } from "@shared/coretrack/lib/preview";
import { isAllReadOnly, useIsReadOnlyView } from "@shared/coretrack/lib/readOnlyView";
import { Separator } from "@shared/components/ui/separator";
import { SidebarTrigger } from "@shared/components/ui/sidebar";

/**
 * Which bar sits under the header. HR-only access (a real HR user, or an Admin previewing
 * HR) gets the prototype's HR view-only bar, which carries "Exit HR preview" in the
 * preview case so the two bars never stack. Any other preview gets the generic bar. A bar
 * shows exactly when the view is read-only (useIsReadOnlyView), the same signal the row menus
 * and the signature dialog use.
 */
function ModeBar() {
  const { accessTypes, preview } = useAuth();
  const readOnlyView = useIsReadOnlyView();
  const switchPreview = useSwitchPreview(ROUTES.dashboard);
  const exit = () => switchPreview(null);

  if (!readOnlyView) return null;
  if (isAllReadOnly(accessTypes)) return <HrViewOnlyBar onExit={preview ? exit : undefined} />;
  if (preview) return <PreviewBar preview={preview} onExit={exit} />;
  return null;
}

export function Header() {
  return (
    <>
      <header className="flex h-14 shrink-0 items-center gap-2 border-b px-4">
        {/* Mobile only. On desktop the collapse control lives in the sidebar's own header
            (SidebarBrand); below md the sidebar is an off-canvas Sheet with nothing on screen to
            open it, so this trigger is the only way in. */}
        <SidebarTrigger className="-ml-1 md:hidden" />
        {/* self-center!: the primitive stretches a vertical separator, which pinned the
            16 px line to the top of the bar instead of centring it. */}
        <Separator orientation="vertical" className="mr-2 h-4 self-center! md:hidden" />
        <div className="min-w-0 flex-1 overflow-hidden">
          <Breadcrumbs />
        </div>
        {/* The current role shows beside the name in the profile trigger (UserMenu). */}
        <UserMenu />
      </header>
      <ModeBar />
    </>
  );
}
