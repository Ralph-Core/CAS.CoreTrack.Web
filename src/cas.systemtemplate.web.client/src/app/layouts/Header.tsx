import { useAuth } from "@app/providers/AuthProvider";

export function Header() {
  const { user } = useAuth();

  return (
    <header className="flex h-14 items-center justify-end border-b px-6">
      <div className="text-right">
        <div className="text-sm font-medium">{user?.fullName ?? "—"}</div>
        <div className="text-xs text-muted-foreground">{user?.accessType ?? "—"}</div>
      </div>
    </header>
  );
}
