import { Breadcrumbs } from "@app/layouts/Breadcrumbs";
import { UserMenu } from "@app/layouts/UserMenu";
import { useAuth } from "@app/providers/AuthProvider";
import { ROUTES } from "@app/routes/routes.config";
import { HrViewOnlyBar } from "@shared/coretrack/components/HrViewOnlyBar";
import { PreviewBar } from "@shared/coretrack/components/PreviewBar";
import { useSwitchPreview } from "@shared/coretrack/lib/preview";
import { Separator } from "@shared/components/ui/separator";
import { SidebarTrigger } from "@shared/components/ui/sidebar";

/**
 * Which bar sits under the header. HR-only access (a real HR user, or an Admin previewing
 * HR) gets the prototype's HR view-only bar, which carries "Exit HR preview" in the
 * preview case so the two bars never stack. Any other preview gets the generic bar.
 */
function ModeBar() {
  const { accessTypes, preview } = useAuth();
  const switchPreview = useSwitchPreview(ROUTES.dashboard);
  const exit = () => switchPreview(null);
  const hrOnly = accessTypes.length > 0 && accessTypes.every((code) => code === "HR_PERSONNEL");

  if (hrOnly) return <HrViewOnlyBar onExit={preview ? exit : undefined} />;
  if (preview) return <PreviewBar preview={preview} onExit={exit} />;
  return null;
}

export function Header() {
  return (
    <>
      <header className="flex h-14 shrink-0 items-center gap-2 border-b px-4">
        <SidebarTrigger className="-ml-1" />
        {/* self-center!: the primitive stretches a vertical separator, which pinned the
            16 px line to the top of the bar instead of centring it. */}
        <Separator orientation="vertical" className="mr-2 h-4 self-center!" />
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
