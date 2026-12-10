// @vitest-environment jsdom
import { describe, expect, it } from "vitest";
import { NavState } from "./navState";

describe("NavState", () => {
  it("defaults all fields", () => {
    const s = new NavState();
    expect(s.lensStart).toBe(0);
    expect(s.rawLensSize).toBe(0);
    expect(s.height).toBe(0);
    expect(s.contentHeights).toEqual({});
    expect(s.maxContent).toBe(0);
  });

  it("derives pixelPerMeter from height and lensSize", () => {
    const s = new NavState({
      height: 500,
      rawLensSize: 100,
      contentHeights: { litho: 100 },
    });
    // 500 / 100 = 5
    expect(s.pixelPerMeter).toBe(5);
  });

  it("uses maxContent for lensSize when rawLensSize is 0", () => {
    const s = new NavState({ rawLensSize: 0, contentHeights: { litho: 80 } });
    expect(s.lensSize).toBe(80);
  });

  it("setLensStart returns a new instance with updated lensStart", () => {
    const a = new NavState({ lensStart: 0 });
    const b = a.setLensStart(10);
    expect(a.lensStart).toBe(0);
    expect(b.lensStart).toBe(10);
    expect(b).not.toBe(a);
  });

  it("setContentHeightFromLayers picks the max toDepth", () => {
    const s = new NavState().setContentHeightFromLayers("litho", [{ toDepth: 5 }, { toDepth: 12 }, { toDepth: 9 }]);
    expect(s.contentHeights.litho).toBe(12);
  });

  it("setContentHeightFromLayers handles undefined layers as 0", () => {
    const s = new NavState().setContentHeightFromLayers("litho", undefined);
    expect(s.contentHeights.litho).toBe(0);
  });

  it("documents pixelPerMeter at each combination of unmeasured height and content", () => {
    // Default state: 0 / 0 -> NaN. Consumers must guard with Number.isFinite.
    expect(Number.isNaN(new NavState().pixelPerMeter)).toBe(true);
    // Height measured but content empty: positive / 0 -> Infinity.
    expect(Number.isFinite(new NavState({ height: 100 }).pixelPerMeter)).toBe(false);
    // Content set but height not yet measured: 0 / positive -> 0.
    expect(new NavState({ contentHeights: { litho: 50 } }).pixelPerMeter).toBe(0);
    // Both measured: normal positive value.
    expect(new NavState({ height: 500, contentHeights: { litho: 100 } }).pixelPerMeter).toBe(5);
  });

  it("auto-clamps lens when content shrinks below current viewport", () => {
    const s = new NavState({ lensStart: 50, rawLensSize: 30, contentHeights: { litho: 100 } });
    expect(s.lensEnd).toBe(80);
    const next = s.setContentHeight("litho", 60);
    expect(next.lensStart + next.lensSize).toBeLessThanOrEqual(60);
  });

  it("setContentRangeFromLayers starts the content at a fromDepth above 0 m", () => {
    const s = new NavState().setContentRangeFromLayers("litho", [
      { fromDepth: -0.7, toDepth: 0 },
      { fromDepth: 0, toDepth: 2.4 },
    ]);
    expect(s.minContent).toBe(-0.7);
    expect(s.maxContent).toBe(2.4);
    expect(s.contentSize).toBeCloseTo(3.1);
  });

  it("setContentRangeFromLayers keeps the content start at 0 when every layer starts below 0 m", () => {
    const s = new NavState().setContentRangeFromLayers("litho", [{ fromDepth: 5, toDepth: 12 }]);
    expect(s.minContent).toBe(0);
    expect(s.maxContent).toBe(12);
  });

  it("uses the content size for lensSize when rawLensSize is 0", () => {
    const s = new NavState({ rawLensSize: 0, contentStarts: { litho: -20 }, contentHeights: { litho: 80 } });
    expect(s.lensSize).toBe(100);
  });

  it("moves the lens up to content that starts above 0 m", () => {
    const s = new NavState({ height: 310 }).setContentRangeFromLayers("litho", [
      { fromDepth: -0.7, toDepth: 0 },
      { fromDepth: 0, toDepth: 2.4 },
    ]);
    expect(s.lensStart).toBe(-0.7);
    expect(s.lensEnd).toBeCloseTo(2.4);
  });

  it("keeps showing all content when a deeper column follows one that starts above 0 m", () => {
    const s = new NavState({ height: 500 })
      .setContentRangeFromLayers("lithology", [{ fromDepth: -0.7, toDepth: 2.4 }])
      .setContentRangeFromLayers("lithologicalDescription", [{ fromDepth: -0.7, toDepth: 5 }]);
    expect(s.lensStart).toBe(-0.7);
    expect(s.lensEnd).toBeCloseTo(5);
  });

  it("keeps showing all content when the lens end misses the content end by a rounding error", () => {
    // -0.1 + (0.2 - -0.1) is 0.20000000000000004 in floating point, just past the content end.
    const s = new NavState({ height: 500 })
      .setContentRangeFromLayers("lithology", [{ fromDepth: -0.1, toDepth: 0.2 }])
      .setContentRangeFromLayers("lithologicalDescription", [{ fromDepth: 0, toDepth: 5 }]);
    expect(s.lensStart).toBe(-0.1);
    expect(s.lensEnd).toBeCloseTo(5);
  });

  it("keeps a lens at the top of the content at the top when the content start moves up", () => {
    const s = new NavState({ height: 500, rawLensSize: 10 })
      .setContentRangeFromLayers("lithology", [{ fromDepth: -0.7, toDepth: 100 }])
      .setContentRangeFromLayers("faciesDescription", [{ fromDepth: -2, toDepth: 100 }]);
    expect(s.lensStart).toBe(-2);
    expect(s.lensSize).toBe(10);
  });

  it("moves the lens down when the content start drops back to 0 m", () => {
    const s = new NavState({
      lensStart: -5,
      rawLensSize: 10,
      contentStarts: { litho: -5 },
      contentHeights: { litho: 100 },
    });
    const next = s.setContentRangeFromLayers("litho", [{ fromDepth: 0, toDepth: 100 }]);
    expect(next.lensStart).toBe(0);
    expect(next.lensSize).toBe(10);
  });
});
