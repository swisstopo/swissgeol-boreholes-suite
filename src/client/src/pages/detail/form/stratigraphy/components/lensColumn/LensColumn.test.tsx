// @vitest-environment jsdom
import { cleanup, render } from "@testing-library/react";
import { afterEach, beforeAll, describe, expect, it, vi } from "vitest";
import { NavState } from "../../navigation/navState.ts";
import { LensColumn } from "./LensColumn.tsx";
import { useLithostratigraphyLensLayers } from "./useLithostratigraphyLensLayers.ts";

vi.mock("./useLithostratigraphyLensLayers.ts", () => ({
  useLithostratigraphyLensLayers: vi.fn(),
}));

const mockUseLensLayers = vi.mocked(useLithostratigraphyLensLayers);

beforeAll(() => {
  // NavigationLens uses useResizeObserver internally; stub ResizeObserver so jsdom doesn't throw.
  global.ResizeObserver = class {
    observe = vi.fn();
    unobserve = vi.fn();
    disconnect = vi.fn();
  };
});

afterEach(() => cleanup());

describe("LensColumn", () => {
  it("renders one background entry per layer inside the navigation lens", () => {
    const navState = new NavState({ height: 500, rawLensSize: 100, contentHeights: { c: 100 } });
    mockUseLensLayers.mockReturnValue({
      validLayers: [
        { id: 1, fromDepth: 0, toDepth: 30, stratigraphyId: 1 },
        { id: 2, fromDepth: 30, toDepth: 100, stratigraphyId: 1 },
      ],
      getColor: () => "rgb(100,100,100)",
    });
    const { container } = render(<LensColumn stratigraphyId={1} navState={navState} setNavState={vi.fn()} />);
    expect(container.querySelectorAll("[data-testid^='scaled-layer-wrapper-']")).toHaveLength(2);
  });

  it("renders no layer entries when layers array is empty", () => {
    const navState = new NavState({ height: 500, rawLensSize: 100, contentHeights: { c: 100 } });
    mockUseLensLayers.mockReturnValue({
      validLayers: [],
      getColor: () => undefined,
    });
    const { container } = render(<LensColumn stratigraphyId={1} navState={navState} setNavState={vi.fn()} />);
    expect(container.querySelectorAll("[data-testid^='scaled-layer-wrapper-']")).toHaveLength(0);
  });

  describe("with content that starts above 0 m", () => {
    // Mounts like the view does (empty content first), then receives content from -10 to 90 m.
    // The overview always shows the whole content: 500 px / 100 m = 5 px per metre.
    const contentAboveSurface = { contentStarts: { c: -10 }, contentHeights: { c: 90 } };

    const renderAboveSurface = (lensStart: number, rawLensSize: number) => {
      mockUseLensLayers.mockReturnValue({
        validLayers: [
          { id: 1, fromDepth: -10, toDepth: -5, stratigraphyId: 1 },
          { id: 2, fromDepth: -5, toDepth: 90, stratigraphyId: 1 },
        ],
        getColor: () => "rgb(100,100,100)",
      });
      const { container, rerender } = render(
        <LensColumn stratigraphyId={1} navState={new NavState({ height: 500 })} setNavState={vi.fn()} />,
      );
      rerender(
        <LensColumn
          stratigraphyId={1}
          navState={new NavState({ height: 500, lensStart, rawLensSize, ...contentAboveSurface })}
          setNavState={vi.fn()}
        />,
      );
      return container;
    };

    it("draws the background layers above 0 m", () => {
      const container = renderAboveSurface(-10, 0);
      expect(container.querySelector("[data-testid='scaled-layer-wrapper-1']")).not.toBeNull();
    });

    it("places the lens frame relative to the content start", () => {
      const container = renderAboveSurface(20, 50);
      // (20 m - (-10 m)) * 5 px per metre
      expect(container.querySelector<HTMLElement>(".react-draggable")?.style.transform).toBe("translate(0px,150px)");
    });
  });
});
