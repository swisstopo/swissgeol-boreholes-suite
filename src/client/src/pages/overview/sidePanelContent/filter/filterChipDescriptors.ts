import type { FC, SVGProps } from "react";
import PolygonIcon from "../../../../assets/icons/polygon.svg?react";
import type { TFunction } from "i18next";
import type { Codelist, Workgroup } from "../../../../api/generated";
import { formatWithThousandsSeparator } from "../../../../components/form/formUtils.ts";
import { capitalizeFirstLetter, formatDate } from "../../../../utils";
import { FilterKey } from "../../filterParsers.ts";
import { PolygonVertices } from "../../polygonFilter.ts";

export interface ChipDescriptor {
  id: string;
  // The chip text, or its accessible name when an icon is shown instead.
  label: string;
  testId: string;
  onDelete: () => void;
  icon?: FC<SVGProps<SVGSVGElement>>;
  tooltip?: string;
}

type FilterFieldMeta =
  | { type: "multiSelectCodelist"; labelKey: string; schema: string }
  | { type: "multiSelectWorkgroup"; labelKey: string }
  | {
      type: "multiSelectString";
      labelKey: string;
      translateValue?: (v: string, t: TFunction) => string;
    }
  | {
      type: "text";
      labelKey: string;
      translateValue?: (v: string, t: TFunction) => string;
      // Shows "Category: value" as the label instead of only the value with the category in a tooltip.
      categoryInLabel?: true;
    }
  | { type: "rangeMin"; labelKey: string }
  | { type: "rangeMax"; labelKey: string }
  | { type: "nullableBoolean"; labelKey: string; allowNull: boolean }
  | { type: "polygon" };

type FilterValueByType = {
  multiSelectCodelist: number[];
  multiSelectWorkgroup: number[];
  multiSelectString: string[];
  text: string;
  rangeMin: number | string; // types for dates and numeric ranges.
  rangeMax: number | string;
  nullableBoolean: "true" | "false" | "null";
  polygon: PolygonVertices;
};

type FilterTypeOf<K extends FilterKey> = (typeof FilterFieldMetaData)[K]["type"];

type MultiSelectCodelistKey = {
  [K in FilterKey]: FilterTypeOf<K> extends "multiSelectCodelist" ? K : never;
}[FilterKey];

type MultiSelectWorkgroupKey = {
  [K in FilterKey]: FilterTypeOf<K> extends "multiSelectWorkgroup" ? K : never;
}[FilterKey];

type MultiSelectStringKey = {
  [K in FilterKey]: FilterTypeOf<K> extends "multiSelectString" ? K : never;
}[FilterKey];

export type ChipDescriptorInputs = {
  activeFilters: Partial<{ [K in FilterKey]: FilterValueByType[FilterTypeOf<K>] }>;
  codelists: Codelist[];
  getCodelistLabel: (c: Codelist) => string;
  workgroups: Workgroup[];
  t: TFunction;
  setField: (key: FilterKey, value: number[] | string[]) => void;
  clearField: (key: FilterKey) => void;
};

// Meta for every key in filterParsers.
// each entry so `FilterTypeOf<K>` can look up the per-key type.
export const FilterFieldMetaData = {
  originalName: { type: "text", labelKey: "originalName" },
  projectName: { type: "text", labelKey: "projectName" },
  name: { type: "text", labelKey: "name" },
  statusId: { type: "multiSelectCodelist", labelKey: "boreholeStatus", schema: "borehole_status" },
  typeId: { type: "multiSelectCodelist", labelKey: "boreholeType", schema: "borehole_type" },
  purposeId: { type: "multiSelectCodelist", labelKey: "purpose", schema: "drilling_purpose" },
  workgroupId: { type: "multiSelectWorkgroup", labelKey: "workgroup" },
  restrictionId: { type: "multiSelectCodelist", labelKey: "restriction", schema: "restriction" },
  canton: { type: "multiSelectString", labelKey: "canton" },
  municipality: { type: "multiSelectString", labelKey: "city" },
  logToolTypeId: { type: "multiSelectCodelist", labelKey: "toolType", schema: "log_tool_type" },
  sourceTypeId: { type: "multiSelectCodelist", labelKey: "sourceType", schema: "source_type" },
  identifierTypeId: { type: "multiSelectCodelist", labelKey: "boreholeIdentifier", schema: "borehole_identifier" },
  // ID codes are often bare numbers that mean nothing without the attribute name.
  identifierValue: { type: "text", labelKey: "boreholeIdentifierValue", categoryInLabel: true },
  // Range chips name their attribute without the unit, so the label keys differ from the filter panel's.
  restrictionUntilFrom: { type: "rangeMin", labelKey: "restrictionUntil" },
  restrictionUntilTo: { type: "rangeMax", labelKey: "restrictionUntil" },
  totalDepthMin: { type: "rangeMin", labelKey: "boreholeLength" },
  totalDepthMax: { type: "rangeMax", labelKey: "boreholeLength" },
  topBedrockFreshMdMin: { type: "rangeMin", labelKey: "topBedrockFresh" },
  topBedrockFreshMdMax: { type: "rangeMax", labelKey: "topBedrockFresh" },
  topBedrockWeatheredMdMin: { type: "rangeMin", labelKey: "topBedrockWeathered" },
  topBedrockWeatheredMdMax: { type: "rangeMax", labelKey: "topBedrockWeathered" },
  nationalInterest: { type: "nullableBoolean", labelKey: "nationalInterest", allowNull: true },
  coreRepositoryStored: { type: "nullableBoolean", labelKey: "coreRepositoryStored", allowNull: true },
  topBedrockIntersected: { type: "nullableBoolean", labelKey: "topBedrockIntersected", allowNull: true },
  hasGroundwater: { type: "nullableBoolean", labelKey: "hasGroundwater", allowNull: true },
  hasGeometry: { type: "nullableBoolean", labelKey: "hasGeometry", allowNull: false },
  hasLogs: { type: "nullableBoolean", labelKey: "hasLogs", allowNull: false },
  hasProfiles: { type: "nullableBoolean", labelKey: "hasProfiles", allowNull: false },
  hasPhotos: { type: "nullableBoolean", labelKey: "hasPhotos", allowNull: false },
  hasDocuments: { type: "nullableBoolean", labelKey: "hasDocuments", allowNull: false },
  workflowStatus: {
    type: "multiSelectString",
    labelKey: "workflowStatus",
    translateValue: (v: string, t: TFunction) => capitalizeFirstLetter(t(`statuses.${v}`)),
  },
  polygon: { type: "polygon" },
} as const satisfies Record<FilterKey, FilterFieldMeta>; // Adding a new parser without adding a meta entry here fails the TypeScript build.

// Order in which chips render. Uses the declaration order of FilterFieldMetaData.
const FilterKeyOrder = Object.keys(FilterFieldMetaData) as FilterKey[];

function resolveCategoryLabel(meta: { labelKey: string }, inputs: ChipDescriptorInputs): string {
  return inputs.t(meta.labelKey);
}

// Shared delete behavior for multiSelect types: remove the value; if nothing
// is left, clear the field entirely so URL state matches
function makeMultiSelectDeleteHandler<T extends number | string>(
  key: FilterKey,
  value: T[],
  id: T,
  inputs: ChipDescriptorInputs,
): () => void {
  return () => {
    const next = value.filter(v => v !== id);
    if (next.length === 0) {
      inputs.clearField(key);
    } else {
      inputs.setField(key, next as number[] | string[]);
    }
  };
}

// Per-type strategy for the generic multiSelect builder. `isLoading` lets
// codelist/workgroup types suppress chips while their lookup table is fetching.
type MultiSelectStrategy<V extends number | string> = {
  isLoading: boolean;
  getLabel: (v: V) => string;
};

function buildMultiSelectDescriptors<V extends number | string>(
  key: FilterKey,
  value: V[],
  meta: { labelKey: string },
  inputs: ChipDescriptorInputs,
  { isLoading, getLabel }: MultiSelectStrategy<V>,
): ChipDescriptor[] {
  if (isLoading) return [];
  const categoryLabel = resolveCategoryLabel(meta, inputs);
  return value.map(v => {
    const valueLabel = getLabel(v);
    return {
      id: `${key}:${v}`,
      label: valueLabel,
      tooltip: `${categoryLabel}: ${valueLabel}`,
      testId: `filter-chip-${key}-${v}`,
      onDelete: makeMultiSelectDeleteHandler(key, value, v, inputs),
    };
  });
}

function buildCodelistMultiSelectDescriptors(
  key: MultiSelectCodelistKey,
  meta: Extract<FilterFieldMeta, { type: "multiSelectCodelist" }>,
  inputs: ChipDescriptorInputs,
): ChipDescriptor[] {
  const value = inputs.activeFilters[key];
  if (value === undefined) return [];
  return buildMultiSelectDescriptors(key, value, meta, inputs, {
    isLoading: inputs.codelists.length === 0,
    getLabel: id => {
      const codelist = inputs.codelists.find(c => c.schema === meta.schema && c.id === id);
      return codelist ? inputs.getCodelistLabel(codelist) : `#${id}`;
    },
  });
}

function buildWorkgroupMultiSelectDescriptors(
  key: MultiSelectWorkgroupKey,
  meta: Extract<FilterFieldMeta, { type: "multiSelectWorkgroup" }>,
  inputs: ChipDescriptorInputs,
): ChipDescriptor[] {
  const value = inputs.activeFilters[key];
  if (value === undefined) return [];
  return buildMultiSelectDescriptors(key, value, meta, inputs, {
    isLoading: inputs.workgroups.length === 0,
    getLabel: id => inputs.workgroups.find(w => w.id === id)?.name ?? `#${id}`,
  });
}

function buildStringMultiSelectDescriptors(
  key: MultiSelectStringKey,
  meta: Extract<FilterFieldMeta, { type: "multiSelectString" }>,
  inputs: ChipDescriptorInputs,
): ChipDescriptor[] {
  const value = inputs.activeFilters[key];
  if (value === undefined) return [];
  return buildMultiSelectDescriptors(key, value, meta, inputs, {
    isLoading: false,
    getLabel: v => (meta.translateValue ? meta.translateValue(v, inputs.t) : v),
  });
}

// Number bounds keep every typed decimal, as the depth inputs show them.
const maxTypedDecimals = 20;

// Depth bounds are numbers, restriction bounds are ISO dates.
function formatRangeBound(value: string | number): string {
  return typeof value === "number" ? formatWithThousandsSeparator(0, maxTypedDecimals, value) : formatDate(value);
}

function buildRangeBoundDescriptor(
  key: FilterKey,
  meta: Extract<FilterFieldMeta, { type: "rangeMin" | "rangeMax" }>,
  value: string | number,
  inputs: ChipDescriptorInputs,
): ChipDescriptor | null {
  // Empty-string date bounds ("restrictionUntil*" uses parseAsString, so the
  // URL can legitimately carry "") shouldn't surface as active filters.
  if (typeof value === "string" && value.trim().length === 0) return null;
  const categoryLabel = resolveCategoryLabel(meta, inputs);
  const symbol = meta.type === "rangeMin" ? ">" : "<";
  return {
    id: key,
    // Already contains both category + value, so no tooltip is needed.
    label: `${categoryLabel} ${symbol} ${formatRangeBound(value)}`,
    testId: `filter-chip-${key}`,
    onDelete: () => inputs.clearField(key),
  };
}

function buildNullableBooleanDescriptor(
  key: FilterKey,
  meta: Extract<FilterFieldMeta, { type: "nullableBoolean" }>,
  value: "true" | "false" | "null",
  inputs: ChipDescriptorInputs,
): ChipDescriptor | null {
  let valueLabel: string;
  if (value === "true") {
    valueLabel = inputs.t("yes");
  } else if (value === "false") {
    valueLabel = inputs.t("no");
  } else if (value === "null" && meta.allowNull) {
    valueLabel = inputs.t("np");
  } else {
    // "null" on a non-nullable field is not a valid selection — hide the chip.
    return null;
  }
  const categoryLabel = resolveCategoryLabel(meta, inputs);
  return {
    id: key,
    // Already contains both category + value, so no tooltip is needed.
    label: `${categoryLabel}: ${valueLabel}`,
    testId: `filter-chip-${key}`,
    // Must use clearField (not setField(key, null)) — for keys in
    // nullableBooleanFilterKeys, setFilterField translates null to the URL
    // literal "null" (meaning "Keine Angabe"), which would keep the chip alive.
    onDelete: () => inputs.clearField(key),
  };
}

function buildTextDescriptor(
  key: FilterKey,
  meta: Extract<FilterFieldMeta, { type: "text" }>,
  value: string,
  inputs: ChipDescriptorInputs,
): ChipDescriptor | null {
  // Empty / whitespace-only strings shouldn't surface as active filters — the
  // underlying query treats them as "no filter".
  if (value.trim().length === 0) return null;
  const categoryLabel = resolveCategoryLabel(meta, inputs);
  const valueLabel = meta.translateValue ? meta.translateValue(value, inputs.t) : value;
  const categoryAndValue = `${categoryLabel}: ${valueLabel}`;
  const descriptorBase = { id: key, testId: `filter-chip-${key}`, onDelete: () => inputs.clearField(key) };
  return meta.categoryInLabel
    ? { ...descriptorBase, label: categoryAndValue }
    : { ...descriptorBase, label: valueLabel, tooltip: categoryAndValue };
}

// The polygon has no value to show as text, so its chip shows the polygon icon.
function buildPolygonDescriptor(inputs: ChipDescriptorInputs): ChipDescriptor {
  return {
    id: "polygon",
    label: inputs.t("polygonSelection"),
    icon: PolygonIcon,
    testId: "polygon-filter-chip",
    onDelete: () => inputs.clearField("polygon"),
  };
}

export function buildFilterChipDescriptors(inputs: ChipDescriptorInputs): ChipDescriptor[] {
  const result: ChipDescriptor[] = [];
  for (const key of FilterKeyOrder) {
    const raw = inputs.activeFilters[key];
    if (raw === undefined || raw === null) continue;
    const meta = FilterFieldMetaData[key];
    switch (meta.type) {
      case "multiSelectCodelist":
        result.push(...buildCodelistMultiSelectDescriptors(key as MultiSelectCodelistKey, meta, inputs));
        break;
      case "multiSelectWorkgroup":
        result.push(...buildWorkgroupMultiSelectDescriptors(key as MultiSelectWorkgroupKey, meta, inputs));
        break;
      case "multiSelectString":
        result.push(...buildStringMultiSelectDescriptors(key as MultiSelectStringKey, meta, inputs));
        break;
      case "text": {
        const descriptor = buildTextDescriptor(key, meta, raw as string, inputs);
        if (descriptor) result.push(descriptor);
        break;
      }
      case "rangeMin":
      case "rangeMax": {
        const descriptor = buildRangeBoundDescriptor(key, meta, raw as string | number, inputs);
        if (descriptor) result.push(descriptor);
        break;
      }
      case "nullableBoolean": {
        const descriptor = buildNullableBooleanDescriptor(key, meta, raw as "true" | "false" | "null", inputs);
        if (descriptor) result.push(descriptor);
        break;
      }
      case "polygon":
        result.push(buildPolygonDescriptor(inputs));
        break;
      default:
        // Exhaustiveness — every type in FilterFieldMeta should be handled.
        meta satisfies never;
        break;
    }
  }
  return result;
}
