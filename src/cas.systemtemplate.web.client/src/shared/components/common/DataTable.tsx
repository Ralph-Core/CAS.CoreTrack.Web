import { flexRender, getCoreRowModel, useReactTable, type ColumnDef } from "@tanstack/react-table";
import { IconArrowDown, IconArrowUp, IconSelector } from "@tabler/icons-react";
import { Button } from "@shared/components/ui/button";
import { Input } from "@shared/components/ui/input";
import { Skeleton } from "@shared/components/ui/skeleton";
import {
  Table, TableBody, TableCell, TableHead, TableHeader, TableRow,
} from "@shared/components/ui/table";

interface DataTableProps<TData> {
  columns: ColumnDef<TData, unknown>[];
  data: TData[];
  isLoading: boolean;
  /** recordsFiltered from the server — what the pager counts. */
  total: number;
  page: number;
  pageSize: number;
  sortColumn: string;
  sortDirection: "asc" | "desc";
  search: string;
  /** Maps a column id to the server-side sortable column name. */
  sortKeyFor?: (columnId: string) => string | undefined;
  onSearchChange: (value: string) => void;
  onSort: (column: string) => void;
  onPageChange: (page: number) => void;
  emptyMessage?: string;
}

/**
 * Server-side table. It never sorts or filters rows itself — it renders the page
 * the server returned and reports intent upward, so the pager cannot disagree
 * with the row count the way a client-side table silently does.
 */
export function DataTable<TData>({
  columns, data, isLoading, total, page, pageSize,
  sortColumn, sortDirection, search, sortKeyFor,
  onSearchChange, onSort, onPageChange,
  emptyMessage = "No records found.",
}: DataTableProps<TData>) {
  // TanStack Table's useReactTable returns functions that close over internal state and
  // cannot be safely auto-memoized, so the React Compiler lint rule skips optimizing this
  // component. That is the compiler correctly declining to memoize an incompatible API,
  // not a bug to fix.
  // eslint-disable-next-line react-hooks/incompatible-library
  const table = useReactTable({ data, columns, getCoreRowModel: getCoreRowModel(), manualPagination: true, manualSorting: true, manualFiltering: true, pageCount: Math.ceil(total / pageSize) });

  const from = total === 0 ? 0 : (page - 1) * pageSize + 1;
  const to = Math.min(page * pageSize, total);
  const lastPage = Math.max(1, Math.ceil(total / pageSize));

  return (
    <div className="space-y-3">
      <Input
        value={search}
        onChange={(event) => onSearchChange(event.target.value)}
        placeholder="Search…"
        className="max-w-xs"
      />

      <div className="rounded-md border">
        <Table>
          <TableHeader>
            {table.getHeaderGroups().map((headerGroup) => (
              <TableRow key={headerGroup.id}>
                {headerGroup.headers.map((header) => {
                  const key = sortKeyFor?.(header.column.id);
                  const active = key !== undefined && key === sortColumn;
                  return (
                    <TableHead key={header.id}>
                      {key ? (
                        <button
                          type="button"
                          className="inline-flex items-center gap-1 font-medium"
                          onClick={() => onSort(key)}
                        >
                          {flexRender(header.column.columnDef.header, header.getContext())}
                          {!active ? <IconSelector className="h-3.5 w-3.5 opacity-50" />
                            : sortDirection === "asc" ? <IconArrowUp className="h-3.5 w-3.5" />
                            : <IconArrowDown className="h-3.5 w-3.5" />}
                        </button>
                      ) : (
                        flexRender(header.column.columnDef.header, header.getContext())
                      )}
                    </TableHead>
                  );
                })}
              </TableRow>
            ))}
          </TableHeader>

          <TableBody>
            {isLoading ? (
              Array.from({ length: 3 }).map((_, rowIndex) => (
                <TableRow key={`skeleton-${rowIndex}`}>
                  {columns.map((_column, cellIndex) => (
                    <TableCell key={`skeleton-${rowIndex}-${cellIndex}`}>
                      <Skeleton className="h-4 w-full" />
                    </TableCell>
                  ))}
                </TableRow>
              ))
            ) : table.getRowModel().rows.length === 0 ? (
              <TableRow>
                <TableCell colSpan={columns.length} className="h-24 text-center text-muted-foreground">
                  {emptyMessage}
                </TableCell>
              </TableRow>
            ) : (
              table.getRowModel().rows.map((row) => (
                <TableRow key={row.id}>
                  {row.getVisibleCells().map((cell) => (
                    <TableCell key={cell.id}>
                      {flexRender(cell.column.columnDef.cell, cell.getContext())}
                    </TableCell>
                  ))}
                </TableRow>
              ))
            )}
          </TableBody>
        </Table>
      </div>

      <div className="flex items-center justify-between text-sm text-muted-foreground">
        <span>{total === 0 ? "No records" : `Showing ${from}–${to} of ${total}`}</span>
        <div className="flex items-center gap-2">
          <Button variant="outline" size="sm" disabled={page <= 1} onClick={() => onPageChange(page - 1)}>
            Previous
          </Button>
          <span className="tabular-nums">Page {page} of {lastPage}</span>
          <Button variant="outline" size="sm" disabled={page >= lastPage} onClick={() => onPageChange(page + 1)}>
            Next
          </Button>
        </div>
      </div>
    </div>
  );
}
