import { useState, type ReactNode } from "react";
import type { ColumnDef } from "@tanstack/react-table";
import { DataTable } from "@shared/components/common/DataTable";
import { LoadError } from "@features/scorecards/components/LoadError";

interface Props<T> {
  columns: ColumnDef<T, unknown>[];
  rows: readonly T[] | undefined;
  isLoading: boolean;
  error: unknown;
  onRetry: () => void;
  /** "the violation types": names what failed to load. */
  what: string;
  search: (rows: readonly T[], needle: string) => T[];
  toolbar?: ReactNode;
  emptyMessage: string;
}

/** A setup list: not server-paged (dozens of rows), so the search filters here. A failed load (the server's non-Admin 409 too) shows its reason. */
export function SetupTable<T>({ columns, rows, isLoading, error, onRetry, what, search, toolbar, emptyMessage }: Props<T>) {
  const [needle, setNeedle] = useState("");
  const shown = search(rows ?? [], needle);
  return (
    <div className="min-w-0 space-y-3">
      {error ? <LoadError error={error} what={what} onRetry={onRetry} /> : null}
      <DataTable
        columns={columns}
        data={shown}
        isLoading={isLoading}
        total={shown.length}
        search={needle}
        onSearchChange={setNeedle}
        toolbar={toolbar}
        searchLabel={`Search ${what}`}
        emptyMessage={needle ? "Nothing matches your search." : emptyMessage}
      />
    </div>
  );
}
