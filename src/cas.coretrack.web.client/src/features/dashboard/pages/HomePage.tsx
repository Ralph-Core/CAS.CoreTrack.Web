import { useAuth } from "@app/providers/AuthProvider";
import { useMenus } from "@app/providers/MenuProvider";
import { Button } from "@shared/components/ui/button";
import { Skeleton } from "@shared/components/ui/skeleton";
import { PageHeader } from "@shared/components/common/PageHeader";
import { usePermission } from "@shared/hooks/usePermission";
import { AnnouncementSlot } from "@features/dashboard/components/AnnouncementSlot";
import { HomeHero } from "@features/dashboard/components/HomeHero";
import { HomeTiles } from "@features/dashboard/components/HomeTiles";
import { ModuleRows } from "@features/dashboard/components/ModuleRows";
import { RecentActivity } from "@features/dashboard/components/RecentActivity";
import { awaitingHeadline, greeting, isAgentView, menuPaths } from "@features/dashboard/lib/homeView";
import { useHome } from "@features/dashboard/queries";

/** public/corebie/corebie.png; BASE_URL because the app is served under /cas/coretrack/, not the domain root. */
const COREBIE_SRC = `${import.meta.env.BASE_URL}corebie/corebie.png`;

export default function HomePage() {
  const { accessTypes } = useAuth();
  const { has } = usePermission();
  const allowed = has("global.view");
  const { data, isLoading, isError, refetch } = useHome(allowed);
  const agent = isAgentView(accessTypes);
  const { menus } = useMenus();

  if (!allowed) {
    return <PageHeader title="Welcome" description="There is nothing to show on your home page yet." />;
  }
  if (isLoading) {
    return (
      <div className="space-y-6" aria-busy="true">
        <Skeleton className="h-28 w-full rounded-xl" />
        <Skeleton className="h-64 w-full rounded-xl" />
      </div>
    );
  }
  if (isError || !data) {
    return (
      <PageHeader
        title="Hi! 👋"
        description="We could not load your home page."
        action={<Button variant="outline" onClick={() => void refetch()}>Try again</Button>}
      />
    );
  }

  const modules = <ModuleRows modules={data.modules} menuPaths={menuPaths(menus)} className="lg:col-span-3" />;

  return (
    <div className="min-w-0 space-y-6">
      <HomeHero
        title={greeting(data.firstName)}
        headline={awaitingHeadline(data.awaitingTotal, data.modules)}
        mascotSrc={COREBIE_SRC}
      />
      <AnnouncementSlot />
      {/* BR-ACC-009: agents see no tiles and no Recent activity (the server sends neither). */}
      {agent ? (
        modules
      ) : (
        <>
          <HomeTiles tiles={data.tiles} />
          <div className="grid items-start gap-6 lg:grid-cols-5">
            {modules}
            {/* From lg the Modules card alone sets the row height: the activity card is taken out of
                flow (absolute) inside a stretched wrapper, so it fills exactly that height and scrolls. */}
            <div className="relative lg:col-span-2 lg:self-stretch">
              <RecentActivity items={data.recent} className="lg:absolute lg:inset-0" />
            </div>
          </div>
        </>
      )}
    </div>
  );
}
