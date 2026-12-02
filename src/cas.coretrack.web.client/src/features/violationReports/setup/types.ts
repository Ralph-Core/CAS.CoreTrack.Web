/**
 * Mirrors `OvrSetupDtos.cs` (JSON is camelCase; the server omits null properties). BR-OVR-006: Admin only.
 * The setup lists return retired rows too (`isActive: false`); retiring is DELETE, reactivating is PUT with `isActive: true`.
 */

/** Violation type, offense level or sanction type: they share one shape; `description` and `requiresExplanation` apply to some. */
export interface SetupListDto {
  id: number;
  code: string;
  name: string;
  description?: string | null;
  requiresExplanation?: boolean;
  displayOrder?: number | null;
  isActive: boolean;
}

/** Create body; update adds `isActive`. Only the fields a kind has are sent. */
export interface SetupListBody {
  code: string;
  name: string;
  description?: string | null;
  requiresExplanation?: boolean;
  displayOrder?: number | null;
  isActive?: boolean;
}

export interface OffenseItemDto {
  id: number;
  violationTypeId?: number | null;
  violationName?: string | null;
  offenseLevelId?: number | null;
  offenseLevelName?: string | null;
  code: string;
  name: string;
  description?: string | null;
  requiresExplanation: boolean;
  displayOrder?: number | null;
  isActive: boolean;
}

export interface OffenseItemBody {
  violationTypeId: number | null;
  offenseLevelId: number;
  code: string;
  name: string;
  description?: string | null;
  requiresExplanation: boolean;
  displayOrder?: number | null;
  isActive?: boolean;
}

export interface LevelMapDto {
  mapId: number;
  violationTypeId: number;
  violationName: string;
  offenseLevelId: number;
  offenseLevelName: string;
}

export interface SanctionMapDto extends LevelMapDto {
  sanctionTypeId: number;
  sanctionName: string;
}

export interface LevelMapBody { violationTypeId: number; offenseLevelId: number }
export interface SanctionMapBody extends LevelMapBody { sanctionTypeId: number }

/** The three lists that share a form and a table. */
export type SetupListKind = "violation-types" | "offense-levels" | "sanction-types";
