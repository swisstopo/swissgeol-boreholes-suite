import { FilterStatsResponse, NullableBooleanCounts } from "../../../../api/borehole.ts";
import { FilterKey } from "../../filterParsers.ts";
import { SearchData } from "./filterData/filterInterfaces.ts";

export const filterForAnonymousMode = (searchData: SearchData[], anonymousModeEnabled: boolean): SearchData[] =>
  anonymousModeEnabled ? searchData.filter(d => !d.hideInAnonymousMode) : searchData;

export const parseBooleanFilterValue = (value: unknown): boolean | null | undefined => {
  if (value === "true") return true;
  if (value === "false") return false;
  if (value === "null") return null;
  return undefined;
};

export const getBooleanCountsForField = (
  stats: FilterStatsResponse | undefined,
  field: string,
): NullableBooleanCounts | undefined => {
  if (!stats) return undefined;
  const value = (stats as unknown as Record<string, unknown>)[field];
  if (!value || typeof value !== "object") return undefined;
  const v = value as { true?: number; false?: number; null?: number };
  return { true: v.true ?? 0, false: v.false ?? 0, null: v.null ?? 0 };
};

export const getDomainCountsForField = (
  stats: FilterStatsResponse | undefined,
  field: string,
): Record<number, number> | undefined => {
  if (!stats) return undefined;
  const value = (stats as unknown as Record<string, unknown>)[field];
  if (!value || typeof value !== "object") return undefined;
  return value as Record<number, number>;
};

/** The number of boreholes matching a filter option, or undefined while the counts are not known. */
export const countOf = <Key extends PropertyKey>(counts: Partial<Record<Key, number>> | undefined, key: Key) =>
  counts === undefined ? undefined : (counts[key] ?? 0);

// Disable when count information is available and there would be zero matches,
// unless the option is already selected (so the user can always clear).
export const hasNoMatches = (count: number | undefined, isSelected: boolean) =>
  count !== undefined && !isSelected && count < 1;

export const textMultiSelectOptions = (
  field: string,
  stats: FilterStatsResponse | undefined,
): { key: string; label: string }[] => {
  if (!stats) return [];
  const value = (stats as unknown as Record<string, unknown>)[field];
  if (!value || typeof value !== "object") return [];
  const counts = value as Record<string, number>;
  return Object.keys(counts)
    .map(key => ({ key, label: key }))
    .sort((a, b) => a.label.localeCompare(b.label));
};

// Filter keys whose parser accepts "null" as a valid literal value (for the "Keine Angabe" option).
export const nullableBooleanFilterKeys: ReadonlySet<FilterKey> = new Set([
  "nationalInterest",
  "coreRepositoryStored",
  "topBedrockIntersected",
  "hasGroundwater",
]);
