// @vitest-environment jsdom
import { createElement, ReactNode } from "react";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import "@testing-library/jest-dom/vitest";
import { fetchApiV2WithApiError } from "../../../../api/fetchApiV2.ts";
import { identifierSearchData } from "./filterData/identifierSearchData.ts";
import { FilterAutocomplete } from "./FilterAutocomplete.tsx";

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
  const wrapper = ({ children }: { children: ReactNode }) =>
    createElement(QueryClientProvider, { client: new QueryClient() }, children);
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
    // The query's abort signal is passed on, so typing on cancels the request.
    expect(signal?.aborted).toBe(false);
    expect(await screen.findByText("ID-7")).toBeInTheDocument();
    expect(screen.getByText("3")).toBeInTheDocument();
  });
});
