import { useMemo, useState } from "react";
import { useDebounce } from "@shared/hooks/useDebounce";
import type { DataTableRequest } from "@shared/types/api.types";

interface UseDataTableOptions {
  /** Must be one of the server's SortableColumns for that resource. */
  defaultSort: string;
  defaultDirection?: "asc" | "desc";
  defaultPageSize?: number;
}

export function useDataTable({
  defaultSort,
  defaultDirection = "asc",
  defaultPageSize = 10,
}: UseDataTableOptions) {
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(defaultPageSize);
  const [sortColumn, setSortColumn] = useState(defaultSort);
  const [sortDirection, setSortDirection] = useState<"asc" | "desc">(defaultDirection);
  const [search, setSearch] = useState("");
  const debouncedSearch = useDebounce(search);

  function onSort(column: string) {
    if (column === sortColumn) {
      setSortDirection((current) => (current === "asc" ? "desc" : "asc"));
    } else {
      setSortColumn(column);
      setSortDirection("asc");
    }
    setPage(1);
  }

  function onPageSizeChange(size: number) {
    setPageSize(size);
    setPage(1);
  }

  const request = useMemo<DataTableRequest>(
    () => ({
      draw: 1,
      start: (page - 1) * pageSize,
      length: pageSize,
      search: debouncedSearch || undefined,
      sortColumn,
      sortDirection,
    }),
    [page, pageSize, debouncedSearch, sortColumn, sortDirection],
  );

  return {
    request,
    page,
    pageSize,
    sortColumn,
    sortDirection,
    search,
    setSearch,
    onSort,
    onPageChange: setPage,
    onPageSizeChange,
  };
}
