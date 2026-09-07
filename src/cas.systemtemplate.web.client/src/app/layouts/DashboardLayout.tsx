import { Outlet } from "react-router-dom";
import { Header } from "@app/layouts/Header";
import { Sidebar } from "@app/layouts/Sidebar";
import { SidebarInset, SidebarProvider } from "@shared/components/ui/sidebar";
import { TooltipProvider } from "@shared/components/ui/tooltip";

export function DashboardLayout() {
  return (
    // SidebarMenuButton renders a Radix Tooltip when collapsed, which throws
    // without a provider above it. Wrapping here covers every tooltip in the app.
    <TooltipProvider delayDuration={0}>
      <SidebarProvider>
        <Sidebar />
        <SidebarInset>
          <Header />
          <main className="flex-1 overflow-auto p-6">
            <Outlet />
          </main>
        </SidebarInset>
      </SidebarProvider>
    </TooltipProvider>
  );
}
