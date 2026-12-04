// @vitest-environment jsdom
import { createElement, ReactNode } from "react";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import "@testing-library/jest-dom/vitest";
import { fetchApiV2WithApiError } from "../../../../api/fetchApiV2.ts";
import { FilterAutocomplete } from "./FilterAutocomplete.tsx";
import { identifierSearchData } from "./filterData/identifierSearchData.ts";

vi.mock("../../../../api/fetchApiV2.ts", () => ({
  fetchApiV2Base: vi.fn(),
  fetchApiV2Legacy: vi.fn(),
  fetchApiV2WithApiError: vi.fn(),
  upload: vi.fn(),
}));

vi.mock("react-i18next", () => ({
  useTranslation: () => ({ t: (key: string) => key }),
}));

const renderIdentifierValueFilter = () => {
  const item = identifierSearchData.find(searchData => searchData.key === "identifierValue");
  if (!item) throw new Error("The identifier filter has no ID code field.");
  const queryClient = new QueryClient();
  const wrapper = ({ children }: { children: ReactNode }) =>
    createElement(QueryClientProvider, { client: queryClient }, children);
  render(<FilterAutocomplete item={item} filterValue={null} onUpdate={vi.fn()} />, { wrapper });
};

afterEach(() => {
  cleanup();
  vi.mocked(fetchApiV2WithApiError).mockReset();
});

describe("FilterAutocomplete", () => {
  it("suggests ID codes with the number of boreholes each returns", async () => {
    vi.mocked(fetchApiV2WithApiError).mockResolvedValue([{ value: "ID-7", count: 3 }]);
    renderIdentifierValueFilter();

    fireEvent.change(screen.getByRole("combobox"), { target: { value: "ID" } });

    await waitFor(() => expect(fetchApiV2WithApiError).toHaveBeenCalled());
    const [url, method, payload, signal] = vi.mocked(fetchApiV2WithApiError).mock.lastCall ?? [];
    expect(url).toBe("borehole/suggest?field=identifierValue&query=ID&limit=10");
    expect(method).toBe("POST");
    expect(payload).toBeNull();
    // The fetch gets the query's abort signal, which TanStack Query aborts once the user has typed past it.
    expect(signal?.aborted).toBe(false);
    const option = await screen.findByRole("option", { name: /ID-7/ });
    expect(within(option).getByText("3")).toBeInTheDocument();
  });

  it("limits the typed text to the length the API accepts", () => {
    renderIdentifierValueFilter();

    expect(screen.getByRole("combobox")).toHaveAttribute("maxlength", "200");
  });
});
