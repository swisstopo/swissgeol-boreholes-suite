// @vitest-environment jsdom
import { act, renderHook, waitFor } from "@testing-library/react";
import { withNuqsTestingAdapter } from "nuqs/adapters/testing";
import { afterEach, beforeEach, describe, expect, it } from "vitest";
import { SessionKeys } from "./SessionKey.ts";
import { saveOverviewParamsInSession, useBoreholeUrlParamsState } from "./useBoreholeUrlParams.ts";

// Opens the overview with the given search params in both the browser URL and the URL state, with the URL adapter set
// up as in the application.
const renderOverviewAt = (search: string) => {
  globalThis.history.replaceState(null, "", `/${search}`);
  return renderHook(() => useBoreholeUrlParamsState(), {
    wrapper: withNuqsTestingAdapter({
      searchParams: search,
      hasMemory: true,
      processUrlSearchParams: saveOverviewParamsInSession,
    }),
  });
};

const saveOverviewInSession = () => {
  sessionStorage.setItem(SessionKeys.canton, "ZH");
  sessionStorage.setItem(SessionKeys.page, "2");
  sessionStorage.setItem(SessionKeys.mapCenterX, "2600000");
  sessionStorage.setItem(SessionKeys.mapCenterY, "1200000");
  sessionStorage.setItem(SessionKeys.mapResolution, "20");
  sessionStorage.setItem(SessionKeys.legend, "contents");
};

describe("useBoreholeUrlParamsState", () => {
  beforeEach(() => {
    sessionStorage.clear();
    globalThis.history.replaceState(null, "", "/");
  });

  afterEach(() => {
    globalThis.history.replaceState(null, "", "/");
  });

  it("saves the legend theme, content segment and expanded state shown on the overview in the session", async () => {
    const { result } = renderOverviewAt("");

    await act(async () => {
      await result.current.setQueryState({ legend: "contents", legendContent: "photos", legendExpanded: false });
    });

    expect(sessionStorage.getItem(SessionKeys.legend)).toBe("contents");
    expect(sessionStorage.getItem(SessionKeys.legendContent)).toBe("photos");
    expect(sessionStorage.getItem(SessionKeys.legendExpanded)).toBe("false");
  });

  it("restores the legend theme, content segment and expanded state from the session when the URL has none", async () => {
    sessionStorage.setItem(SessionKeys.legend, "contents");
    sessionStorage.setItem(SessionKeys.legendContent, "documents");
    sessionStorage.setItem(SessionKeys.legendExpanded, "false");
    const { result } = renderOverviewAt("");

    await act(async () => {
      await result.current.restoreParamsFromSession();
    });

    expect(result.current.legend).toBe("contents");
    expect(result.current.legendContent).toBe("documents");
    expect(result.current.legendExpanded).toBe(false);
  });

  it("keeps the legend expanded on the profile segment when the session holds no state for it", async () => {
    const { result } = renderOverviewAt("");

    await act(async () => {
      await result.current.restoreParamsFromSession();
    });

    expect(result.current.legendExpanded).toBe(true);
    expect(result.current.legendContent).toBe("profile");
  });

  it("keeps the legend params of the URL instead of the ones in the session", async () => {
    sessionStorage.setItem(SessionKeys.legend, "restriction");
    sessionStorage.setItem(SessionKeys.legendContent, "photos");
    sessionStorage.setItem(SessionKeys.legendExpanded, "true");
    const { result } = renderOverviewAt("?legend=boreholeType&legendContent=documents&legendExpanded=false");

    await act(async () => {
      await result.current.restoreParamsFromSession();
    });

    expect(result.current.legend).toBe("boreholeType");
    expect(result.current.legendContent).toBe("documents");
    expect(result.current.legendExpanded).toBe(false);
  });

  it("skips saved values that are not valid params", async () => {
    sessionStorage.setItem(SessionKeys.page, "second");
    sessionStorage.setItem(SessionKeys.mapCenterX, "2600000");
    sessionStorage.setItem(SessionKeys.mapCenterY, "1200000");
    sessionStorage.setItem(SessionKeys.mapResolution, "fine");
    sessionStorage.setItem(SessionKeys.legend, "geology");
    const { result } = renderOverviewAt("");

    await act(async () => {
      await result.current.restoreParamsFromSession();
    });

    expect(result.current.tableState.page).toBe(0);
    expect(result.current.mapCenter).toEqual([2600000, 1200000]);
    expect(result.current.mapResolution).toBe(500);
    expect(result.current.legend).toBeNull();
  });

  it("restores filters, table, map view and legend from the session when the URL has no overview params", async () => {
    saveOverviewInSession();
    const { result } = renderOverviewAt("");

    await act(async () => {
      await result.current.restoreParamsFromSession();
    });

    expect(result.current.activeFilters).toEqual({ canton: ["ZH"] });
    expect(result.current.tableState.page).toBe(2);
    expect(result.current.mapCenter).toEqual([2600000, 1200000]);
    expect(result.current.mapResolution).toBe(20);
    expect(result.current.legend).toBe("contents");
  });

  it("ignores the session when the URL holds a map view", async () => {
    saveOverviewInSession();
    const { result } = renderOverviewAt("?mapCenterX=2500000&mapCenterY=1100000");

    await act(async () => {
      await result.current.restoreParamsFromSession();
    });

    expect(result.current.activeFilters).toEqual({});
    expect(result.current.tableState.page).toBe(0);
    expect(result.current.mapCenter).toEqual([2500000, 1100000]);
    expect(result.current.mapResolution).toBe(500);
    expect(result.current.legend).toBeNull();
  });

  it("ignores the saved map view and table page when the URL holds only a filter", async () => {
    saveOverviewInSession();
    const { result } = renderOverviewAt("?canton=BE");

    await act(async () => {
      await result.current.restoreParamsFromSession();
    });

    expect(result.current.activeFilters).toEqual({ canton: ["BE"] });
    expect(result.current.tableState.page).toBe(0);
    expect(result.current.mapCenter).toBeNull();
    expect(result.current.mapResolution).toBe(500);
  });

  it("shows the map view set on the overview", async () => {
    const { result } = renderOverviewAt("");

    act(() => {
      result.current.setMapView([2600000, 1200000], 20);
    });

    await waitFor(() => {
      expect(result.current.mapCenter).toEqual([2600000, 1200000]);
      expect(result.current.mapResolution).toBe(20);
    });
  });

  it("saves the overview params of every URL update in the session", async () => {
    sessionStorage.setItem(SessionKeys.name, "Borehole 1");
    const { result } = renderOverviewAt("?legend=contents&bottomDrawerOpen=true");

    await act(async () => {
      result.current.setMapView([2600000, 1200000], 20);
      await result.current.setQueryState({ canton: ["ZH", "BE"] });
    });

    expect(sessionStorage.getItem(SessionKeys.canton)).toBe("ZH,BE");
    expect(sessionStorage.getItem(SessionKeys.mapCenterX)).toBe("2600000");
    expect(sessionStorage.getItem(SessionKeys.mapCenterY)).toBe("1200000");
    expect(sessionStorage.getItem(SessionKeys.mapResolution)).toBe("20");
    expect(sessionStorage.getItem(SessionKeys.legend)).toBe("contents");
    expect(sessionStorage.getItem(SessionKeys.bottomDrawerOpen)).toBe("true");
    expect(sessionStorage.getItem(SessionKeys.name)).toBeNull();
  });

  it("keeps URL updates made after leaving the overview out of the session", async () => {
    sessionStorage.setItem(SessionKeys.legend, "contents");
    const { result } = renderOverviewAt("?legend=contents");

    globalThis.history.pushState(null, "", "/1000013/location");
    await act(async () => {
      await result.current.setQueryState({ canton: ["ZH"], legend: null });
    });

    expect(sessionStorage.getItem(SessionKeys.canton)).toBeNull();
    expect(sessionStorage.getItem(SessionKeys.legend)).toBe("contents");
  });

  it("keeps the map view out of the URL once the overview is left", async () => {
    const { result } = renderOverviewAt("");

    globalThis.history.pushState(null, "", "/1000013/location");
    act(() => {
      result.current.setMapView([2600000, 1200000], 20);
    });

    await waitFor(() => expect(result.current.mapCenter).toBeNull());
    expect(result.current.mapResolution).toBe(500);
  });
});
