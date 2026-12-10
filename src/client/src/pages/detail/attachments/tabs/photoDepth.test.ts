import { describe, expect, it } from "vitest";
import { comparePhotoDepths } from "./photoDepth.ts";

describe("comparePhotoDepths", () => {
  it("orders photos by upper depth as numbers, not as text", () => {
    const photos = [
      { fromDepth: 169, toDepth: 179 },
      { fromDepth: 17, toDepth: 26 },
      { fromDepth: 100.5, toDepth: 110 },
      { fromDepth: 2, toDepth: 5 },
    ];

    const sorted = photos.toSorted(comparePhotoDepths);

    expect(sorted).toEqual([
      { fromDepth: 2, toDepth: 5 },
      { fromDepth: 17, toDepth: 26 },
      { fromDepth: 100.5, toDepth: 110 },
      { fromDepth: 169, toDepth: 179 },
    ]);
  });

  it("orders photos with the same upper depth by lower depth", () => {
    const photos = [
      { fromDepth: 10, toDepth: 120 },
      { fromDepth: 10, toDepth: 20 },
    ];

    const sorted = photos.toSorted(comparePhotoDepths);

    expect(sorted).toEqual([
      { fromDepth: 10, toDepth: 20 },
      { fromDepth: 10, toDepth: 120 },
    ]);
  });

  it("treats photos with the same depth range as equal", () => {
    expect(comparePhotoDepths({ fromDepth: 17, toDepth: 26 }, { fromDepth: 17, toDepth: 26 })).toBe(0);
  });
});
