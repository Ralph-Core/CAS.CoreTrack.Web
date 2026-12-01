import type { FolderNodeDto } from "@features/fileManager/types";

/** A folder with its children, in the server's order (by name). */
export interface TreeNode {
  folderId: number;
  folderName: string;
  children: TreeNode[];
}

/**
 * Builds the tree from the flat `GET /folders/tree` list (`parentFolderId` absent = the top level). A node whose
 * parent is not in the list (a stale read) is shown at the top level rather than dropped.
 */
export function buildTree(nodes: readonly FolderNodeDto[]): TreeNode[] {
  const byId = new Map<number, TreeNode>(
    nodes.map((n) => [n.folderId, { folderId: n.folderId, folderName: n.folderName, children: [] }]),
  );
  const roots: TreeNode[] = [];
  for (const n of nodes) {
    const node = byId.get(n.folderId)!;
    const parent = n.parentFolderId === undefined ? undefined : byId.get(n.parentFolderId);
    (parent ? parent.children : roots).push(node);
  }
  return roots;
}

function findNode(list: readonly TreeNode[], folderId: number): TreeNode | undefined {
  for (const node of list) {
    if (node.folderId === folderId) return node;
    const inner = findNode(node.children, folderId);
    if (inner) return inner;
  }
  return undefined;
}

/** The ids of `folderId` and every folder below it. */
export function subtreeIds(roots: readonly TreeNode[], folderId: number): Set<number> {
  const ids = new Set<number>();
  const collect = (node: TreeNode) => {
    ids.add(node.folderId);
    node.children.forEach(collect);
  };
  const start = findNode(roots, folderId);
  if (start) collect(start);
  return ids;
}

/** The ancestors of `folderId` (nearest last), from the flat list; empty for a top-level or unknown folder. */
export function ancestorIds(nodes: readonly FolderNodeDto[], folderId: number | null): number[] {
  const parentOf = new Map(nodes.map((n) => [n.folderId, n.parentFolderId]));
  const chain: number[] = [];
  let current = folderId === null ? undefined : parentOf.get(folderId);
  while (current !== undefined && !chain.includes(current)) {
    chain.unshift(current);
    current = parentOf.get(current);
  }
  return chain;
}

/** One row of the move dialog's picker. */
export interface MoveTarget {
  /** `null` = the top level. */
  folderId: number | null;
  label: string;
  depth: number;
  /** Why it cannot be chosen (the item itself or one of its descendants; the folder it is already in), else null. */
  disabledReason: string | null;
}

const ALREADY_HERE = "Already in this folder";
const INTO_ITSELF = "A folder cannot be moved into itself or a folder inside it";

/**
 * The move picker, the top level first then the tree depth-first. When moving a folder, that folder and everything
 * below it is disabled (BR-FMG-002: the server refuses it too), and the item's current folder is disabled as a no-op.
 */
export function moveTargets(
  roots: readonly TreeNode[],
  item: { kind: "folder" | "file"; id: number },
  currentFolderId: number | null,
): MoveTarget[] {
  const blocked = item.kind === "folder" ? subtreeIds(roots, item.id) : new Set<number>();
  const targets: MoveTarget[] = [
    { folderId: null, label: "Top level", depth: 0, disabledReason: currentFolderId === null ? ALREADY_HERE : null },
  ];
  const walk = (nodes: readonly TreeNode[], depth: number) => {
    for (const node of nodes) {
      targets.push({
        folderId: node.folderId,
        label: node.folderName,
        depth,
        disabledReason: blocked.has(node.folderId)
          ? INTO_ITSELF
          : node.folderId === currentFolderId ? ALREADY_HERE : null,
      });
      walk(node.children, depth + 1);
    }
  };
  walk(roots, 1);
  return targets;
}
