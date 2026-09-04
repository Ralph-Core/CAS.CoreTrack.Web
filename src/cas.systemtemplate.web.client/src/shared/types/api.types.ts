/** Mirrors CAS.SystemTemplate.Application.Common.Models.ApiResponse.
 *  The server omits null properties (DefaultIgnoreCondition.WhenWritingNull),
 *  so `errors` and `data` are optional, not merely nullable. */
export interface ApiResponse<T = void> {
  isSuccess: boolean;
  message: string;
  errors?: Record<string, string[]>;
  data?: T;
}

/** Client-supplied; the server treats every value as untrusted. */
export interface DataTableRequest {
  draw: number;
  start: number;
  length: number;
  search?: string;
  sortColumn?: string;
  sortDirection: "asc" | "desc";
}

export interface DataTableResponse<T> {
  draw: number;
  recordsTotal: number;
  recordsFiltered: number;
  data: T[];
}

export interface DropDownDto {
  id: number;
  name: string;
}
