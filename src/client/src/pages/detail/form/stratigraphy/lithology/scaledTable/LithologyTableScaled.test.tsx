// @vitest-environment jsdom
import { Dispatch, SetStateAction } from "react";
import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, beforeAll, describe, expect, it, vi } from "vitest";
import "@testing-library/jest-dom/vitest";
import { I18nextProvider, initReactI18next } from "react-i18next";
import i18n from "i18next";
import { NavState } from "../../navigation/navState.ts";
import { FaciesDescription, LithologicalDescription, Lithology } from "../../stratigraphy.ts";
import { LithologyTableScaled } from "./LithologyTableScaled.tsx";

vi.mock("../lithologyLabels.tsx", () => ({
  LithologyLabels: ({ lithology }: { lithology: { id: number } }) => <div>litho-{lithology.id}</div>,
}));
vi.mock("../faciesDescriptionLabels.tsx", () => ({
  FaciesDescriptionLabels: ({ description }: { description: { id: number } }) => <div>facies-{description.id}</div>,
}));

// Not awaited: the test harness only needs the resources registered synchronously.
void i18n.use(initReactI18next).init({
  lng: "en",
  resources: {
    en: {
      translation: {
        copyToClipboard: "Copy to clipboard",
      },
    },
  },
  interpolation: { escapeValue: false },
});

beforeAll(() => {
  // jsdom doesn't provide ResizeObserver; NavigationChild's resize hook needs a stub.
  global.ResizeObserver = class {
    observe = vi.fn();
    unobserve = vi.fn();
    disconnect = vi.fn();
  };
});

afterEach(() => {
  cleanup();
});

const lithology = (overrides: Partial<Lithology> = {}): Lithology => ({
  id: 1,
  stratigraphyId: 1,
  fromDepth: 0,
  toDepth: 10,
  isUnconsolidated: false,
  hasBedding: false,
  ...overrides,
});

const lithologicalDescription = (overrides: Partial<LithologicalDescription> = {}): LithologicalDescription => ({
  id: 1,
  stratigraphyId: 1,
  fromDepth: 0,
  toDepth: 10,
  description: "desc",
  ...overrides,
});

const faciesDescription = (overrides: Partial<FaciesDescription> = {}): FaciesDescription => ({
  id: 1,
  stratigraphyId: 1,
  fromDepth: 0,
  toDepth: 10,
  faciesId: null,
  ...overrides,
});

const renderTable = (props: {
  lithologies: ReadonlyArray<Lithology>;
  lithologicalDescriptions: ReadonlyArray<LithologicalDescription>;
  faciesDescriptions: ReadonlyArray<FaciesDescription>;
}) => {
  const navState = new NavState({ height: 500, rawLensSize: 50, contentHeights: { c: 50 } });
  return render(
    <I18nextProvider i18n={i18n}>
      <LithologyTableScaled {...props} navState={navState} setNavState={vi.fn()} />
    </I18nextProvider>,
  );
};

describe("LithologyTableScaled", () => {
  it("renders one scaled cell per layer in each of the three data columns", () => {
    renderTable({
      lithologies: [lithology({ id: 1, fromDepth: 0, toDepth: 5 }), lithology({ id: 2, fromDepth: 5, toDepth: 10 })],
      lithologicalDescriptions: [lithologicalDescription({ id: 11, fromDepth: 0, toDepth: 10 })],
      faciesDescriptions: [faciesDescription({ id: 21, fromDepth: 0, toDepth: 10 })],
    });
    expect(screen.getByTestId("scaled-layer-wrapper-1")).toBeInTheDocument();
    expect(screen.getByTestId("scaled-layer-wrapper-2")).toBeInTheDocument();
    expect(screen.getByTestId("scaled-layer-wrapper-11")).toBeInTheDocument();
    expect(screen.getByTestId("scaled-layer-wrapper-21")).toBeInTheDocument();
  });

  it("filters out layers with null depths", () => {
    renderTable({
      lithologies: [
        lithology({ id: 1, fromDepth: 0, toDepth: 5 }),
        lithology({ id: 2, fromDepth: null, toDepth: null }),
      ],
      lithologicalDescriptions: [],
      faciesDescriptions: [],
    });
    expect(screen.getByTestId("scaled-layer-wrapper-1")).toBeInTheDocument();
    expect(screen.queryByTestId("scaled-layer-wrapper-2")).toBeNull();
  });

  it("reports layers above 0 m as the start of the content", () => {
    const setNavState = vi.fn<Dispatch<SetStateAction<NavState>>>();
    render(
      <I18nextProvider i18n={i18n}>
        <LithologyTableScaled
          lithologies={[]}
          lithologicalDescriptions={[
            lithologicalDescription({ id: 11, fromDepth: -0.7, toDepth: 0 }),
            lithologicalDescription({ id: 12, fromDepth: 0, toDepth: 2.4 }),
          ]}
          faciesDescriptions={[]}
          navState={new NavState({ height: 500 })}
          setNavState={setNavState}
        />
      </I18nextProvider>,
    );
    const update = setNavState.mock.lastCall?.[0];
    const next = typeof update === "function" ? update(new NavState({ height: 500 })) : update;
    expect(next?.minContent).toBe(-0.7);
    expect(next?.lensStart).toBe(-0.7);
  });
});
