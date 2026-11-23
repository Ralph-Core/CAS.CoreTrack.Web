import { useAuth } from "@app/providers/AuthProvider";
import { useMenus } from "@app/providers/MenuProvider";
import { Button } from "@shared/components/ui/button";
import { Skeleton } from "@shared/components/ui/skeleton";
import { PageHeader } from "@shared/components/common/PageHeader";
import { SummaryTiles } from "@shared/coretrack/components/SummaryTiles";
import { usePermission } from "@shared/hooks/usePermission";
import { AnnouncementSlot } from "@features/dashboard/components/AnnouncementSlot";
import { ModuleRows } from "@features/dashboard/components/ModuleRows";
import { RecentActivity } from "@features/dashboard/components/RecentActivity";
import { awaitingSummary, greeting, isAgentView, menuPaths, toSummaryTiles } from "@features/dashboard/lib/homeView";
import { useHome } from "@features/dashboard/queries";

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
      <div className="space-y-4" aria-busy="true">
        <Skeleton className="h-8 w-56" />
        <Skeleton className="h-40 w-full" />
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

  return (
    <div className="space-y-6">
      <PageHeader title={greeting(data.firstName)} description={awaitingSummary(data.awaitingTotal, data.modules)} />
      <AnnouncementSlot />
      {agent ? null : <SummaryTiles tiles={toSummaryTiles(data.tiles)} label="Home summary" />}
      <ModuleRows modules={data.modules} menuPaths={menuPaths(menus)} />
      {agent ? null : <RecentActivity items={data.recent} />}
    </div>
  );
}
