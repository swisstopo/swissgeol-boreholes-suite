// @vitest-environment jsdom
import { FC, PropsWithChildren } from "react";
import { act, cleanup, fireEvent, renderHook, screen, waitFor, within } from "@testing-library/react";
import { NuqsTestingAdapter } from "nuqs/adapters/testing";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { BoreholeUrlParamsProvider } from "../../boreholeUrlParamsProvider.tsx";
import { SessionKeys } from "../../SessionKey.ts";
import { useBoreholeUrlParams } from "../../useBoreholeUrlParams.ts";
import { boreholeSearchData } from "./filterData/boreholeSearchData.ts";
import { FilterInputConfig } from "./filterData/filterInterfaces.ts";
import { ListFilter } from "./listFilter.tsx";
import { useActiveFilterRequest } from "./useActiveFilterRequest.ts";

vi.mock("react-i18next", () => ({
  useTranslation: () => ({ t: (key: string) => key }),
}));

const urlParamsWrapper = (searchParams: string): FC<PropsWithChildren> => {
  const Wrapper: FC<PropsWithChildren> = ({ children }) => (
    <NuqsTestingAdapter searchParams={searchParams} hasMemory>
      <BoreholeUrlParamsProvider>{children}</BoreholeUrlParamsProvider>
    </NuqsTestingAdapter>
  );
  return Wrapper;
};

const totalDepthFilters: FilterInputConfig = {
  id: 1,
  name: "borehole",
  translationId: "borehole",
  isSelected: true,
  searchData: boreholeSearchData.filter(item => item.key === "totalDepthMin" || item.key === "totalDepthMax"),
};

const restrictionUntilFilters: FilterInputConfig = {
  ...totalDepthFilters,
  searchData: boreholeSearchData.filter(
    item => item.key === "restrictionUntilFrom" || item.key === "restrictionUntilTo",
  ),
};

const groundwaterFilter: FilterInputConfig = {
  ...totalDepthFilters,
  searchData: boreholeSearchData.filter(item => item.key === "hasGroundwater"),
};

// Renders fields of the filter drawer next to whatever the hook under test reads.
const filterDrawerWrapper = (inputConfig: FilterInputConfig, searchParams = ""): FC<PropsWithChildren> => {
  const UrlParams = urlParamsWrapper(searchParams);
  const Wrapper: FC<PropsWithChildren> = ({ children }) => (
    <UrlParams>
      <ListFilter inputConfig={inputConfig} stats={undefined} />
      {children}
    </UrlParams>
  );
  return Wrapper;
};

// Renders fields of the filter drawer next to the request they produce.
const renderFilters = (inputConfig: FilterInputConfig, searchParams = "") =>
  renderHook(() => useActiveFilterRequest(), { wrapper: filterDrawerWrapper(inputConfig, searchParams) }).result;

const renderTotalDepthFilters = (searchParams = "") => renderFilters(totalDepthFilters, searchParams);

// Types one character after the other, as a user does.
const type = (input: HTMLInputElement, text: string) => {
  for (const character of text) {
    fireEvent.change(input, { target: { value: input.value + character } });
  }
};

// Leaving the field applies the filter at once.
const typeAndLeave = (input: HTMLInputElement, text: string) => {
  type(input, text);
  fireEvent.blur(input);
};

// Without leaving the field, the filter applies a second after typing stops.
const afterApplyDelay = { timeout: 2000 };

const renderFilterRequestFromLink = (searchParams: string) =>
  renderHook(() => useActiveFilterRequest(), { wrapper: urlParamsWrapper(searchParams) }).result.current;

const renderRestoredFilterRequest = async () => {
  const { result } = renderHook(() => ({ request: useActiveFilterRequest(), urlParams: useBoreholeUrlParams() }), {
    wrapper: urlParamsWrapper(""),
  });
  await act(async () => {
    await result.current.urlParams.restoreFilterParamsFromSession();
  });
  return result.current.request;
};

describe("active filter request", () => {
  beforeEach(() => {
    sessionStorage.clear();
  });

  afterEach(() => {
    cleanup();
  });

  describe("for screen readers", () => {
    it("names each range bound after its range", () => {
      renderTotalDepthFilters();

      expect(screen.getByLabelText("totalDepth from")).toBeDefined();
      expect(screen.getByLabelText("totalDepth to")).toBeDefined();
    });

    it("names an option group after its title and marks the selected option as pressed", () => {
      renderFilters(groundwaterFilter);
      const group = screen.getByRole("group", { name: "hasGroundwater" });

      fireEvent.click(within(group).getByRole("button", { name: "yes" }));

      expect(within(group).getByRole("button", { name: "yes", pressed: true })).toBeDefined();
      expect(within(group).getByRole("button", { name: "no", pressed: false })).toBeDefined();
    });
  });

  describe("from typing in the filter drawer", () => {
    // A date picker changes its value with every digit of the year typed.
    it("applies a date typed digit by digit", async () => {
      const request = renderFilters(restrictionUntilFilters);
      const lowerBound = screen.getByLabelText<HTMLInputElement>("restrictionUntilFilterTitle afterDate");

      for (const value of ["0002-06-30", "0020-06-30", "0202-06-30", "2025-06-30"]) {
        fireEvent.change(lowerBound, { target: { value } });
      }

      await waitFor(() => expect(request.current.restrictionUntilFrom).toBe("2025-06-30"), afterApplyDelay);
    });

    it("applies the date the field shows, however early its year", async () => {
      const request = renderFilters(restrictionUntilFilters);
      const upperBound = screen.getByLabelText<HTMLInputElement>("restrictionUntilFilterTitle beforeDate");

      fireEvent.change(upperBound, { target: { value: "1750-01-01" } });
      fireEvent.blur(upperBound);

      await waitFor(() => expect(request.current.restrictionUntilTo).toBe("1750-01-01"));
    });

    it("sends no date the API cannot read, such as one with a five-digit year", async () => {
      const request = renderFilters(restrictionUntilFilters);
      const lowerBound = screen.getByLabelText<HTMLInputElement>("restrictionUntilFilterTitle afterDate");

      fireEvent.change(lowerBound, { target: { value: "2025-06-30" } });
      fireEvent.blur(lowerBound);
      await waitFor(() => expect(request.current.restrictionUntilFrom).toBe("2025-06-30"));

      fireEvent.change(lowerBound, { target: { value: "20255-06-30" } });
      fireEvent.blur(lowerBound);
      await waitFor(() => expect(request.current.restrictionUntilFrom).toBeUndefined());
    });

    it("clears the typed text when the filters are reset elsewhere", async () => {
      const urlParams = renderHook(() => useBoreholeUrlParams(), {
        wrapper: filterDrawerWrapper(totalDepthFilters),
      }).result;
      const lowerBound = screen.getByLabelText<HTMLInputElement>("totalDepth from");
      typeAndLeave(lowerBound, "12");
      await waitFor(() => expect(urlParams.current.activeFilters.totalDepthMin).toBe(12));

      act(() => urlParams.current.resetFilter());

      await waitFor(() => expect(lowerBound.value).toBe(""));
    });

    it("applies a yes or no option and clears it on a second click", async () => {
      const request = renderFilters(groundwaterFilter);

      fireEvent.click(screen.getByRole("button", { name: "yes" }));
      await waitFor(() => expect(request.current.hasGroundwater).toBe("true"));

      fireEvent.click(screen.getByRole("button", { name: "yes" }));
      await waitFor(() => expect(request.current.hasGroundwater).toBeUndefined());
    });

    it("ignores letters typed into a depth field", async () => {
      const request = renderTotalDepthFilters();

      typeAndLeave(screen.getByLabelText<HTMLInputElement>("totalDepth from"), "12X");

      await waitFor(() => expect(request.current.totalDepthMin).toBe(12));
    });

    it("reads a typed decimal comma as a decimal point and keeps the minus sign", async () => {
      const request = renderTotalDepthFilters();

      typeAndLeave(screen.getByLabelText<HTMLInputElement>("totalDepth to"), "-1,5");

      await waitFor(() => expect(request.current.totalDepthMax).toBe(-1.5));
    });

    it("shows thousands separators and applies the plain number", async () => {
      const request = renderTotalDepthFilters();
      const lowerBound = screen.getByLabelText<HTMLInputElement>("totalDepth from");

      typeAndLeave(lowerBound, "1250");

      await waitFor(() => expect(request.current.totalDepthMin).toBe(1250));
      expect(lowerBound.value).toBe("1'250");
    });

    it("keeps a number that is still being typed when the filter applies it", async () => {
      const request = renderTotalDepthFilters();
      const lowerBound = screen.getByLabelText<HTMLInputElement>("totalDepth from");

      type(lowerBound, "1.");

      await waitFor(() => expect(request.current.totalDepthMin).toBe(1), afterApplyDelay);
      expect(lowerBound.value).toBe("1.");
    });

    it("applies no filter for a field holding only a minus sign", async () => {
      const request = renderTotalDepthFilters("?totalDepthMin=5");
      const lowerBound = screen.getByLabelText<HTMLInputElement>("totalDepth from");

      fireEvent.change(lowerBound, { target: { value: "" } });
      type(lowerBound, "-");

      await waitFor(() => expect(request.current.totalDepthMin).toBeUndefined(), afterApplyDelay);
      expect(lowerBound.value).toBe("-");
    });
  });

  describe("from a filter link", () => {
    it("drops IDs outside the range the API accepts", () => {
      const request = renderFilterRequestFromLink("?statusId=1,99999999999");

      expect(request.statusId).toEqual([1]);
    });

    it("drops a list with more entries than the API accepts", () => {
      const municipalities = Array.from({ length: 101 }, (_, index) => `Municipality${index}`).join(",");

      const request = renderFilterRequestFromLink(`?municipality=${municipalities}&canton=AG`);

      expect(request.municipality).toBeUndefined();
      expect(request.canton).toEqual(["AG"]);
    });

    it("drops an empty list", () => {
      const request = renderFilterRequestFromLink("?statusId=&typeId=2");

      expect(request.statusId).toBeUndefined();
      expect(request.typeId).toEqual([2]);
    });

    it("drops unknown workflow statuses", () => {
      const request = renderFilterRequestFromLink("?workflowStatus=Draft,Archived");

      expect(request.workflowStatus).toEqual(["Draft"]);
    });

    it("drops a date bound that is not a real calendar date", () => {
      const request = renderFilterRequestFromLink("?restrictionUntilFrom=2024-02-30&restrictionUntilTo=2025-06-30");

      expect(request.restrictionUntilFrom).toBeUndefined();
      expect(request.restrictionUntilTo).toBe("2025-06-30");
    });

    it("drops a date bound the date picker does not accept", () => {
      const request = renderFilterRequestFromLink("?restrictionUntilFrom=0000-12-31&restrictionUntilTo=1750-01-01");

      expect(request.restrictionUntilFrom).toBeUndefined();
      expect(request.restrictionUntilTo).toBe("1750-01-01");
    });

    it("drops a date bound in another format", () => {
      const request = renderFilterRequestFromLink("?restrictionUntilFrom=30.06.2025&restrictionUntilTo=2025-06-30T12");

      expect(request.restrictionUntilFrom).toBeUndefined();
      expect(request.restrictionUntilTo).toBeUndefined();
    });
  });

  describe("from restored filters", () => {
    it("drops values the filter drawer could not have produced and keeps the others", async () => {
      sessionStorage.setItem(SessionKeys.statusId, "1,99999999999");
      sessionStorage.setItem(SessionKeys.workflowStatus, "Draft,Archived");
      sessionStorage.setItem(SessionKeys.restrictionUntilFrom, "2024-02-30");
      sessionStorage.setItem(SessionKeys.restrictionUntilTo, "2025-06-30");
      sessionStorage.setItem(SessionKeys.totalDepthMin, "X");
      sessionStorage.setItem(SessionKeys.totalDepthMax, "-12.5");

      const request = await renderRestoredFilterRequest();

      expect(request.statusId).toEqual([1]);
      expect(request.workflowStatus).toEqual(["Draft"]);
      expect(request.restrictionUntilFrom).toBeUndefined();
      expect(request.restrictionUntilTo).toBe("2025-06-30");
      expect(request.totalDepthMin).toBeUndefined();
      expect(request.totalDepthMax).toBe(-12.5);
    });
  });
});
