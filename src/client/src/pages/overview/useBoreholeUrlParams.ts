import { createContext, useCallback, useContext } from "react";
import {
  parseAsArrayOf,
  parseAsBoolean,
  parseAsFloat,
  parseAsInteger,
  parseAsString,
  parseAsStringLiteral,
  useQueryStates,
} from "nuqs";
import {
  ContentSegment,
  contentSegments,
  defaultContentSegment,
  LegendThemeKey,
  legendThemeKeys,
} from "../../components/map/legend/legendThemes.ts";
import { parseAsPolygon, PolygonVertices } from "./polygonFilter.ts";
import { SessionKeys } from "./SessionKey.ts";
import { nullableBooleanFilterKeys } from "./sidePanelContent/filter/filterUtils.ts";

const overviewPathname = "/";

// Pagination & sort for borehole table
const tableParsers = {
  page: parseAsInteger.withDefault(0),
  pageSize: parseAsInteger.withDefault(100),
  orderBy: parseAsString.withDefault("name"),
  direction: parseAsString.withDefault("ASC"),
  bottomDrawerOpen: parseAsBoolean.withDefault(false),
};

const mapParsers = {
  mapResolution: parseAsFloat.withDefault(500),
  mapCenterX: parseAsFloat,
  mapCenterY: parseAsFloat,
};

// Without a value, the legend shows its first available theme and the contents theme its first segment. The legend
// starts expanded.
const legendParsers = {
  legend: parseAsStringLiteral(legendThemeKeys),
  legendContent: parseAsStringLiteral(contentSegments).withDefault(defaultContentSegment),
  legendExpanded: parseAsBoolean.withDefault(true),
};

// Filter fields
export const filterParsers = {
  originalName: parseAsString,
  projectName: parseAsString,
  name: parseAsString,
  statusId: parseAsArrayOf(parseAsInteger),
  typeId: parseAsArrayOf(parseAsInteger),
  purposeId: parseAsArrayOf(parseAsInteger),
  workgroupId: parseAsArrayOf(parseAsInteger),
  restrictionId: parseAsArrayOf(parseAsInteger),
  canton: parseAsArrayOf(parseAsString),
  municipality: parseAsArrayOf(parseAsString),
  logToolTypeId: parseAsArrayOf(parseAsInteger),
  sourceTypeId: parseAsArrayOf(parseAsInteger),
  identifierTypeId: parseAsArrayOf(parseAsInteger),
  identifierValue: parseAsString,
  restrictionUntilFrom: parseAsString,
  restrictionUntilTo: parseAsString,
  totalDepthMin: parseAsFloat,
  totalDepthMax: parseAsFloat,
  topBedrockFreshMdMin: parseAsFloat,
  topBedrockFreshMdMax: parseAsFloat,
  topBedrockWeatheredMdMin: parseAsFloat,
  topBedrockWeatheredMdMax: parseAsFloat,
  nationalInterest: parseAsStringLiteral(["true", "false", "null"] as const),
  coreRepositoryStored: parseAsStringLiteral(["true", "false", "null"] as const),
  topBedrockIntersected: parseAsStringLiteral(["true", "false", "null"] as const),
  hasGroundwater: parseAsStringLiteral(["true", "false", "null"] as const),
  hasGeometry: parseAsStringLiteral(["true", "false", "null"] as const),
  hasLogs: parseAsStringLiteral(["true", "false", "null"] as const),
  hasProfiles: parseAsStringLiteral(["true", "false", "null"] as const),
  hasPhotos: parseAsStringLiteral(["true", "false", "null"] as const),
  hasDocuments: parseAsStringLiteral(["true", "false", "null"] as const),
  workflowStatus: parseAsArrayOf(parseAsString),
  polygon: parseAsPolygon,
};

export type FilterKey = keyof typeof filterParsers;

// The params every consumer of the overview reads from one URL state, see BoreholeUrlParamsProvider.
const sharedParsers = { ...filterParsers, ...tableParsers, ...legendParsers };

const allParsers = { ...sharedParsers, ...mapParsers };

type OverviewParamKey = keyof typeof allParsers;

const overviewParamKeys = Object.keys(allParsers) as OverviewParamKey[];
const sharedParamKeys = Object.keys(sharedParsers) as (keyof typeof sharedParsers)[];
const mapParamKeys = Object.keys(mapParsers) as (keyof typeof mapParsers)[];

// A URL with any overview param describes the whole overview, a missing param means its default.
const hasOverviewParamsInUrl = () => {
  const urlParams = new URLSearchParams(globalThis.location.search);
  return overviewParamKeys.some(key => urlParams.has(key));
};

/**
 * Keeps the overview params of the URL in the session, so returning to the overview from another page restores them.
 * The overview's URL adapter calls it right before every URL update, so the session follows the URL even when React
 * has not rendered the update yet: nuqs renders URL updates in transitions, which can still be pending when the
 * overview is left. Updates while another page is shown are left out.
 */
export const saveOverviewParamsInSession = (search: URLSearchParams) => {
  if (globalThis.location.pathname !== overviewPathname) return search;
  overviewParamKeys.forEach(key => {
    const value = search.get(key);
    if (value === null) {
      sessionStorage.removeItem(SessionKeys[key]);
    } else {
      sessionStorage.setItem(SessionKeys[key], value);
    }
  });
  return search;
};

const readParamsFromSession = (keys: readonly OverviewParamKey[]) => {
  const values: Record<string, unknown> = {};
  keys.forEach(key => {
    // Checked before parsing: the boolean parser reads any string, even an empty one, as a value.
    const sessionValue = sessionStorage.getItem(SessionKeys[key]);
    if (sessionValue === null) return;
    const parsed = allParsers[key].parse(sessionValue);
    if (parsed !== null) values[key] = parsed;
  });
  return values;
};

export const useBoreholeUrlParamsState = () => {
  const [queryState, setQueryState] = useQueryStates(sharedParsers);
  // The map view has a URL state of its own. The map writes it whenever it comes to rest, often right after a filter
  // changed. nuqs renders URL updates in transitions, and an update of a URL state while such a transition is pending
  // rebuilds that state from the URL before it: in a shared state, the filter value set just before was lost.
  const [mapView, setMapViewParams] = useQueryStates(mapParsers);
  const filterState = Object.fromEntries((Object.keys(filterParsers) as FilterKey[]).map(k => [k, queryState[k]])) as {
    [K in FilterKey]: (typeof queryState)[K];
  };
  const activeFilters = Object.fromEntries(Object.entries(filterState).filter(([, value]) => value !== null));
  const tableState = Object.fromEntries(
    (Object.keys(tableParsers) as (keyof typeof tableParsers)[]).map(k => [k, queryState[k]]),
  ) as { [K in keyof typeof tableParsers]: (typeof queryState)[K] };

  // Encodes a filter value into the form `setQueryState` expects, with the special-cases for
  // booleans and nullable-boolean keys.
  const encodeFilterValue = useCallback(
    (key: FilterKey, value: string | string[] | number[] | PolygonVertices | boolean | null | undefined): unknown => {
      if (value === true) return "true";
      if (value === false) return "false";
      // Preserve the "null" literal ("Keine Angabe") for nullable boolean filter keys.
      if (value === null && nullableBooleanFilterKeys.has(key)) return "null";
      // Any other null/undefined clears the URL param.
      if (value === null || value === undefined) return null;
      return value;
    },
    [],
  );

  // Every filter mutation also resets the page in the SAME setQueryState call. Splitting the
  // page reset into a separate setQueryState invocation on the merged useQueryStates instance
  // races and one update overwrites the other.
  // The setQueryState promises below are deliberately not awaited: they resolve once the router
  // transition has finished, and none of these setters report that back to their callers.
  const setFilterField = useCallback(
    (key: FilterKey, value: string | string[] | number[] | PolygonVertices | boolean | null | undefined) => {
      void setQueryState({ [key]: encodeFilterValue(key, value), page: 0 });
    },
    [encodeFilterValue, setQueryState],
  );

  // Removes the param from the URL entirely. Unlike `setFilterField(key, null)`, which preserves
  // the literal "null" in the URL for nullable boolean keys (meaning "Keine Angabe"), this helper
  // always drops the key so downstream consumers see an unset filter. Page resets atomically
  // for the same reason as `setFilterField`.
  const clearFilterField = useCallback(
    (key: FilterKey) => {
      void setQueryState({ [key]: null, page: 0 });
      sessionStorage.removeItem(SessionKeys[key as keyof typeof SessionKeys]);
    },
    [setQueryState],
  );

  const mapCenter: [number, number] | null =
    mapView.mapCenterX !== null && mapView.mapCenterY !== null ? [mapView.mapCenterX, mapView.mapCenterY] : null;

  // Center and resolution in one call, see setFilterField for why separate calls race.
  // The map can still come to rest after a navigation away has started, while the overview is still mounted. nuqs
  // would then write the view into the URL of the next page.
  const setMapView = useCallback(
    (center: [number, number], resolution: number) => {
      if (globalThis.location.pathname !== overviewPathname) return;
      void setMapViewParams({ mapCenterX: center[0], mapCenterY: center[1], mapResolution: resolution });
    },
    [setMapViewParams],
  );

  const resetFilter = () => {
    // Set all filter keys to null to remove them from the URL, and reset to page 0 in the
    // same setQueryState call, see setFilterField for why this must be atomic.
    const nulled = Object.fromEntries(Object.keys(filterParsers).map(k => [k, null]));
    void setQueryState({ ...nulled, page: 0 });
    (Object.keys(filterParsers) as Array<FilterKey>).forEach(key => {
      sessionStorage.removeItem(SessionKeys[key as keyof typeof SessionKeys]);
    });
  };

  // The session only fills a URL without overview params, as returning to the overview from a borehole leaves it.
  // Both calls in the same tick end up in one URL update.
  const restoreParamsFromSession = useCallback(async () => {
    if (hasOverviewParamsInUrl()) return;
    await Promise.all([
      setQueryState(readParamsFromSession(sharedParamKeys)),
      setMapViewParams(readParamsFromSession(mapParamKeys)),
    ]);
  }, [setQueryState, setMapViewParams]);

  const activeFilterCount = Object.values(activeFilters).filter(v => v !== null).length;

  return {
    activeFilters,
    filterPolygon: queryState.polygon,
    setFilterField,
    clearFilterField,
    resetFilter,
    tableState,
    setQueryState,
    restoreParamsFromSession,
    legend: queryState.legend,
    setLegend: (legend: LegendThemeKey) => {
      void setQueryState({ legend });
    },
    legendContent: queryState.legendContent,
    setLegendContent: (legendContent: ContentSegment) => {
      void setQueryState({ legendContent });
    },
    legendExpanded: queryState.legendExpanded,
    setLegendExpanded: (expanded: boolean) => {
      void setQueryState({ legendExpanded: expanded });
    },
    activeFilterCount,
    mapResolution: mapView.mapResolution,
    mapCenter,
    setMapView,
    bottomDrawerOpen: tableState.bottomDrawerOpen,
    setBottomDrawerOpen: (v: boolean) => {
      void setQueryState({ bottomDrawerOpen: v });
    },
  };
};

type BoreholeUrlParams = ReturnType<typeof useBoreholeUrlParamsState>;

export const BoreholeUrlParamsContext = createContext<BoreholeUrlParams | null>(null);

export const useBoreholeUrlParams = (): BoreholeUrlParams => {
  const context = useContext(BoreholeUrlParamsContext);
  if (context === null) {
    throw new Error("useBoreholeUrlParams must be used within a BoreholeUrlParamsProvider");
  }
  return context;
};
