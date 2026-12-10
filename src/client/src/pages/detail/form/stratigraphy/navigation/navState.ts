type Heights = Readonly<Record<string, number>>;

// The lens bounds are float sums (lensStart + lensSize) that can miss a content boundary by a
// rounding error, for example -0.7 + 3.1 gives 2.3999999999999995 instead of 2.4. Comparisons
// against content boundaries allow this much slack.
export const DEPTH_ROUNDING_TOLERANCE_M = 1e-9;

interface NavStateInit {
  lensStart?: number;
  rawLensSize?: number;
  height?: number;
  contentHeights?: Heights;
  contentStarts?: Heights;
}

interface DepthRangeLayer {
  fromDepth: number | null;
  toDepth: number | null;
}

const getMax = (heights: Heights): number => {
  const values = Object.values(heights);
  return values.length === 0 ? 0 : Math.max(...values);
};

export class NavState {
  // At which depth in meter does the visible part begin
  readonly lensStart: number;

  // How many meters are visible. Zero is a special value and means 'use maxContent'.
  readonly rawLensSize: number;

  // Height of the body area in pixels (the row each NavigationContainer's bodyRef points at).
  readonly height: number;

  // What is the maximum depth in meters of the content
  // This is a dictionary. Every child should enter its value on a separate key
  readonly contentHeights: Heights;

  // What is the minimum depth in meters of the content, keyed like contentHeights. Depths above
  // the reference point are negative. minContent is never deeper than 0, so the view keeps
  // starting at 0 m when no layer lies above it.
  readonly contentStarts: Heights;

  // calculated values
  readonly maxContent: number;
  readonly minContent: number;
  // How many meters the content spans, from minContent to maxContent
  readonly contentSize: number;
  readonly pixelPerMeter: number;
  readonly lensSize: number;
  readonly lensEnd: number;

  constructor(init: NavStateInit = {}) {
    this.lensStart = init.lensStart ?? 0;
    this.rawLensSize = init.rawLensSize ?? 0;
    this.height = init.height ?? 0;
    this.contentHeights = Object.freeze({ ...init.contentHeights });
    this.contentStarts = Object.freeze({ ...init.contentStarts });
    this.maxContent = getMax(this.contentHeights);
    this.minContent = Math.min(0, ...Object.values(this.contentStarts));
    this.contentSize = this.maxContent - this.minContent;
    this.lensSize = this.rawLensSize === 0 ? this.contentSize : this.rawLensSize;
    this.pixelPerMeter = this.height / this.lensSize;
    this.lensEnd = this.lensStart + this.lensSize;
    Object.freeze(this);
  }

  with(changes: NavStateInit): NavState {
    return new NavState({
      lensStart: this.lensStart,
      rawLensSize: this.rawLensSize,
      height: this.height,
      contentHeights: this.contentHeights,
      contentStarts: this.contentStarts,
      ...changes,
    });
  }

  setLensStart(value: number): NavState {
    return this.with({ lensStart: value });
  }

  setLensSize(value: number): NavState {
    return this.with({ rawLensSize: value });
  }

  setHeight(value: number): NavState {
    return this.with({ height: value });
  }

  // The content starts at 0 m. For panels that stack their layers from 0 m downwards.
  setContentHeightFromLayers(name: string, layers: ReadonlyArray<{ toDepth: number | null }> | undefined): NavState {
    const height = layers?.reduce((acc, l) => Math.max(acc, l.toDepth ?? 0), 0) ?? 0;
    return this.setContentHeight(name, height);
  }

  // The content starts at the shallowest fromDepth when it lies above 0 m. For panels that place
  // every layer at its own depth, so layers above the reference point stay reachable.
  setContentRangeFromLayers(name: string, layers: ReadonlyArray<DepthRangeLayer> | undefined): NavState {
    const start = layers?.reduce((acc, l) => Math.min(acc, l.fromDepth ?? 0), 0) ?? 0;
    const height = layers?.reduce((acc, l) => Math.max(acc, l.toDepth ?? 0), 0) ?? 0;
    const updated = this.with({
      contentStarts: { ...this.contentStarts, [name]: start },
      contentHeights: { ...this.contentHeights, [name]: height },
    });
    // A lens at the top of the content stays at the top when the content start moves, so a view
    // that shows all content keeps doing so.
    const isLensAtContentStart = this.lensStart === this.minContent;
    return updated
      .with({ lensStart: isLensAtContentStart ? updated.minContent : this.lensStart })
      .withLensInsideContent();
  }

  setContentHeight(name: string, height: number): NavState {
    return this.with({ contentHeights: { ...this.contentHeights, [name]: height } }).withLensInsideContent();
  }

  private withLensInsideContent(): NavState {
    if (
      this.lensStart >= this.minContent - DEPTH_ROUNDING_TOLERANCE_M &&
      this.lensEnd <= this.maxContent + DEPTH_ROUNDING_TOLERANCE_M
    ) {
      return this;
    }
    if (this.lensSize >= this.contentSize) {
      return this.with({ lensStart: this.minContent, rawLensSize: this.contentSize });
    }
    return this.with({
      lensStart: Math.max(this.minContent, Math.min(this.lensStart, this.maxContent - this.lensSize)),
    });
  }
}
