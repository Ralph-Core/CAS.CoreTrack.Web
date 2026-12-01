import { IconFile, IconFolder } from "@tabler/icons-react";

interface NameCellProps {
  folder: boolean;
  name: string;
  /** Folders in the contents table open on click. */
  onOpen?: () => void;
}

/** The Name column: a folder or file icon and the name (a button when it opens something). */
export function NameCell({ folder, name, onOpen }: NameCellProps) {
  const Icon = folder ? IconFolder : IconFile;
  return (
    <div className="flex min-w-0 max-w-96 items-center gap-2">
      <Icon aria-hidden className={folder ? "size-4 shrink-0 text-primary" : "size-4 shrink-0 text-muted-foreground"} />
      {onOpen ? (
        <button type="button" onClick={onOpen} className="min-w-0 break-words text-left font-medium underline-offset-4 hover:underline focus-visible:underline">
          {name}
        </button>
      ) : (
        <span className="min-w-0 break-words">{name}</span>
      )}
    </div>
  );
}
