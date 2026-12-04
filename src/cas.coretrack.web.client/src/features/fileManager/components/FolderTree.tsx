import { useState } from "react";
import { IconChevronRight, IconFolder, IconFolderOpen, IconFolders } from "@tabler/icons-react";
import { cn } from "@shared/lib/cn";
import type { TreeNode } from "@features/fileManager/lib/tree";

interface FolderTreeProps {
  roots: readonly TreeNode[];
  /** The open folder; `null` = top level. */
  current: number | null;
  /** Ancestors of the open folder: kept expanded so it is always visible. */
  ancestors: readonly number[];
  onOpen: (folderId: number | null) => void;
}

const row = "flex min-h-8 min-w-0 flex-1 items-center gap-2 rounded-md px-2 py-1 text-left text-sm outline-none transition-colors hover:bg-muted focus-visible:ring-3 focus-visible:ring-ring/50";

/** The folder tree (left). Each folder is a button; the open one carries `aria-current`. */
export function FolderTree({ roots, current, ancestors, onOpen }: FolderTreeProps) {
  return (
    <nav aria-label="Folders" className="space-y-0.5">
      <button type="button" onClick={() => onOpen(null)} aria-current={current === null ? "page" : undefined}
        className={cn(row, "w-full flex-none", current === null && "bg-muted font-medium")}>
        <IconFolders aria-hidden className="size-4 shrink-0 text-primary" />
        <span className="truncate">All files</span>
      </button>
      <ul className="space-y-0.5">
        {roots.map((node) => (
          <TreeItem key={node.folderId} node={node} depth={0} current={current} ancestors={ancestors} onOpen={onOpen} />
        ))}
      </ul>
    </nav>
  );
}

function TreeItem({ node, depth, current, ancestors, onOpen }: { node: TreeNode; depth: number } & Omit<FolderTreeProps, "roots">) {
  // Collapsed by the user; ancestors of the open folder always show their children.
  const [collapsed, setCollapsed] = useState(false);
  const hasChildren = node.children.length > 0;
  const expanded = hasChildren && (ancestors.includes(node.folderId) || !collapsed);
  const selected = current === node.folderId;
  const Icon = selected || expanded ? IconFolderOpen : IconFolder;
  return (
    <li>
      <div className="flex items-center" style={{ paddingLeft: `${depth * 0.75}rem` }}>
        {hasChildren ? (
          <button type="button" aria-label={`${expanded ? "Collapse" : "Expand"} ${node.folderName}`} aria-expanded={expanded}
            onClick={() => setCollapsed(expanded)} className="grid size-6 shrink-0 place-items-center rounded-md hover:bg-muted">
            <IconChevronRight aria-hidden className={cn("size-3.5 transition-transform", expanded && "rotate-90")} />
          </button>
        ) : <span aria-hidden className="size-6 shrink-0" />}
        <button type="button" onClick={() => onOpen(node.folderId)} aria-current={selected ? "page" : undefined}
          className={cn(row, selected && "bg-muted font-medium")}>
          <Icon aria-hidden className="size-4 shrink-0 text-primary" />
          <span className="truncate">{node.folderName}</span>
        </button>
      </div>
      {expanded ? (
        <ul className="space-y-0.5">
          {node.children.map((child) => (
            <TreeItem key={child.folderId} node={child} depth={depth + 1} current={current} ancestors={ancestors} onOpen={onOpen} />
          ))}
        </ul>
      ) : null}
    </li>
  );
}
