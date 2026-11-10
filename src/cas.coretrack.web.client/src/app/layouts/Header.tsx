import { Breadcrumbs } from "@app/layouts/Breadcrumbs";
import { UserMenu } from "@app/layouts/UserMenu";
import { Separator } from "@shared/components/ui/separator";
import { SidebarTrigger } from "@shared/components/ui/sidebar";

export function Header() {
  return (
    <header className="flex h-14 shrink-0 items-center gap-2 border-b px-4">
      <SidebarTrigger className="-ml-1" />
      <Separator orientation="vertical" className="mr-2 h-4" />
      <Breadcrumbs />
      <div className="ml-auto">
        <UserMenu />
      </div>
    </header>
  );
}
