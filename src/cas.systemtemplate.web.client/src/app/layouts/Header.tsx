import { useAuth } from "@app/providers/AuthProvider";
import { Separator } from "@shared/components/ui/separator";
import { SidebarTrigger } from "@shared/components/ui/sidebar";

export function Header() {
  const { user } = useAuth();

  return (
    <header className="flex h-14 shrink-0 items-center gap-2 border-b px-4">
      <SidebarTrigger className="-ml-1" />
      <Separator orientation="vertical" className="mr-2 h-4" />
      <div className="ml-auto text-right">
        <div className="text-sm font-medium">{user?.fullName ?? "—"}</div>
        <div className="text-xs text-muted-foreground">{user?.accessType ?? "—"}</div>
      </div>
    </header>
  );
}
