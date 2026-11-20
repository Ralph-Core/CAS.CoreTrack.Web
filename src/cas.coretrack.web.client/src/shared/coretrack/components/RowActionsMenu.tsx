import { useState, type ComponentType } from "react";
import { IconDots } from "@tabler/icons-react";
import { ConfirmDialog } from "@shared/components/common/ConfirmDialog";
import { Button } from "@shared/components/ui/button";
import {
  DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuLabel,
  DropdownMenuSeparator, DropdownMenuTrigger,
} from "@shared/components/ui/dropdown-menu";
import { usePermission } from "@shared/hooks/usePermission";
import { useIsPreviewing } from "@shared/coretrack/lib/preview";
import { groupRowActions, type RowActionRule } from "@shared/coretrack/lib/rowActions";

export interface RowActionConfirm {
  /** Default "Are you sure?" (the old portal's wording). */
  title?: string;
  /** Default "This record will be removed and will no longer be available." */
  description?: string;
  /** Default "Yes, Delete it!" */
  confirmLabel?: string;
}

export interface RowAction extends RowActionRule {
  id: string;
  label: string;
  icon?: ComponentType<{ className?: string }>;
  /** Server permission string; the action is left out when the user lacks it. */
  permission?: string;
  /**
   * Runs the action. For a confirmed action the dialog stays open (buttons disabled)
   * until the returned promise settles, then closes. Handle errors (toast) inside.
   */
  onSelect: () => void | Promise<unknown>;
  /** Ask first. Destructive actions always ask (BR-SIG-004); this only changes the wording. */
  confirm?: RowActionConfirm;
}

export interface RowActionsMenuProps {
  /** Menu header and accessible name, e.g. "Record #31". */
  label: string;
  actions: readonly RowAction[];
  /** The row's status, e.g. "Pending" | "Completed". */
  status?: string | null;
  /** Force read-only (e.g. HR view-only). Previews are read-only automatically. */
  readOnly?: boolean;
}

/**
 * The one ⋯ button in a table's first, untitled column. Shows only the actions that
 * apply to the row (status, flags, permission, read-only), destructive ones last after
 * a divider in red, and runs every destructive action through ConfirmDialog.
 * Renders nothing when no action applies.
 */
export function RowActionsMenu({ label, actions, status, readOnly = false }: RowActionsMenuProps) {
  const { has } = usePermission();
  const previewing = useIsPreviewing();
  const [confirming, setConfirming] = useState<RowAction | null>(null);
  const [pending, setPending] = useState(false);

  const gated = actions.map((action) =>
    action.permission && !has(action.permission) ? { ...action, when: false } : action,
  );
  const { main, destructive } = groupRowActions(gated, { status, readOnly: readOnly || previewing });

  if (main.length === 0 && destructive.length === 0 && !confirming) return null;

  function choose(action: RowAction) {
    if (action.destructive || action.confirm) setConfirming(action);
    else void action.onSelect();
  }

  async function runConfirmed() {
    if (!confirming) return;
    setPending(true);
    try {
      await confirming.onSelect();
    } finally {
      setPending(false);
      setConfirming(null);
    }
  }

  const renderItem = (action: RowAction) => {
    const Icon = action.icon;
    return (
      <DropdownMenuItem
        key={action.id}
        variant={action.destructive ? "destructive" : "default"}
        onSelect={() => choose(action)}
      >
        {Icon ? <Icon aria-hidden /> : null}
        {action.label}
      </DropdownMenuItem>
    );
  };

  return (
    <>
      <DropdownMenu>
        <DropdownMenuTrigger asChild>
          <Button variant="ghost" size="icon-sm" aria-label={`Actions for ${label}`}>
            <IconDots aria-hidden />
          </Button>
        </DropdownMenuTrigger>
        <DropdownMenuContent align="start" className="w-auto min-w-52">
          <DropdownMenuLabel>{label}</DropdownMenuLabel>
          <DropdownMenuSeparator />
          {main.map(renderItem)}
          {main.length > 0 && destructive.length > 0 ? <DropdownMenuSeparator /> : null}
          {destructive.map(renderItem)}
        </DropdownMenuContent>
      </DropdownMenu>

      <ConfirmDialog
        open={confirming !== null}
        title={confirming?.confirm?.title ?? "Are you sure?"}
        description={
          confirming?.confirm?.description ??
          "This record will be removed and will no longer be available."
        }
        confirmLabel={confirming?.confirm?.confirmLabel ?? "Yes, Delete it!"}
        isPending={pending}
        onConfirm={() => void runConfirmed()}
        onCancel={() => !pending && setConfirming(null)}
      />
    </>
  );
}
