/** Mirrors the server's HomeDto (GET /api/dashboard/home). */
export interface HomeTileDto {
  label: string;
  /** null: the module is not built yet. */
  value: number | null;
}

export interface HomeModuleDto {
  key: string;
  title: string;
  /** null: no source yet, so the row shows an em dash and is not a link. 0 is a real count. */
  awaitingCount: number | null;
  route: string;
}

export interface RecentActivityDto {
  /** Module key. */
  module: string;
  moduleTitle: string;
  recordId: number;
  subjectName: string;
  action: string;
  /** Manila wall-clock time (ADR 0009); shown as written. */
  at: string;
}

export interface HomeDto {
  firstName: string;
  awaitingTotal: number;
  tiles: HomeTileDto[];
  modules: HomeModuleDto[];
  recent: RecentActivityDto[];
}
