import { Map } from "ol";
import TileLayer from "ol/layer/Tile";
import VectorLayer from "ol/layer/Vector";
import { get as getProjection } from "ol/proj";
import TileWMS from "ol/source/TileWMS";
import VectorSource from "ol/source/Vector";
import WMTS, { Options as WMTSOptions } from "ol/source/WMTS";
import WMTSTileGrid from "ol/tilegrid/WMTS";
import { PolygonVertices } from "../../pages/overview/polygonFilter.ts";
import { swissExtent } from "../basemapSelector/basemaps";
import { LegendTheme } from "./legend/legendThemes.ts";

interface SerializedTileGrid {
  origins_?: number[][];
  resolutions_?: number[];
  matrixIds_?: string[];
}

type PersistedWMTSOptions = Omit<WMTSOptions, "tileGrid"> & {
  tileGrid: SerializedTileGrid;
};

interface BaseLayerConfig {
  visibility: boolean;
  transparency: number;
  position: number;
  Identifier: string;
  Title?: string;
  Abstract?: string;
  queryable?: boolean;
  url?: string;
  conf?: PersistedWMTSOptions | null;
}

interface WMTSLayerConfig extends BaseLayerConfig {
  type: "WMTS";
  conf: PersistedWMTSOptions;
}

interface WMSLayerConfig extends BaseLayerConfig {
  type: "WMS";
  url: string;
}

export type LayerConfig = WMTSLayerConfig | WMSLayerConfig;

export interface MapComponentProps {
  geoJson: object | null;
  highlighted: number[];
  hover: (ids: number[]) => void;
  layers: Record<string, LayerConfig>;
  selected: (id: number | null) => void;
  polygonSelectionEnabled: boolean;
  setPolygonSelectionEnabled: (enabled: boolean) => void;
  filterPolygon: PolygonVertices | null;
  setFilterPolygon: (vertices: PolygonVertices | null) => void;
  displayErrorMessage: (message: string) => void;
  mapResolution: number;
  mapCenter: [number, number] | null;
  // Called whenever the map comes to rest after a pan, a zoom or a fit, and once after the first render.
  onViewChange: (center: [number, number], resolution: number) => void;
  isLoading: boolean;
  legendTheme: LegendTheme;
  // Undefined when there is only one legend theme to show.
  onSwitchLegendTheme: (() => void) | undefined;
}

export const SRS = "EPSG:2056";

// ────────────────────── Helper functions ──────────────────────

export function addWMTSLayerToMap(map: Map, identifier: string, layer: WMTSLayerConfig, overlays: TileLayer[]) {
  const tileGridConfig = {
    ...layer.conf.tileGrid,
    origin: undefined,
    origins: layer.conf.tileGrid.origins_,
    resolutions: layer.conf.tileGrid.resolutions_ ?? [],
    matrixIds: layer.conf.tileGrid.matrixIds_ ?? [],
  };

  const wmtsOptions: WMTSOptions = {
    ...layer.conf,
    tileGrid: new WMTSTileGrid(tileGridConfig),
    projection: getProjection(SRS)!,
  };

  const wmtsLayer = new TileLayer({
    visible: layer.visibility,
    opacity: 1,
    extent: swissExtent,
    source: new WMTS(wmtsOptions),
    zIndex: layer.position + 1,
  });
  wmtsLayer.set("name", identifier);
  overlays.push(wmtsLayer);
  map.addLayer(wmtsLayer);
}

export function addWMSLayerToMap(
  map: Map,
  identifier: string,
  layer: WMSLayerConfig,
  overlays: TileLayer[],
  extent: number[],
) {
  const wmsLayer = new TileLayer({
    visible: layer.visibility,
    opacity: 1 - layer.transparency / 100,
    extent: extent,
    source: new TileWMS({
      url: layer.url,
      params: {
        LAYERS: layer.Identifier,
        TILED: true,
        SRS: SRS,
        transition: 0,
      },
    }),
    zIndex: layer.position + 1,
  });
  wmsLayer.set("name", identifier);
  overlays.push(wmsLayer);
  map.addLayer(wmsLayer);
}

export function getDrawSource(map: Map): VectorSource | null {
  const drawLayer = map
    .getLayers()
    .getArray()
    .find(l => l.get("name") === "draw");
  return drawLayer ? (drawLayer as VectorLayer<VectorSource>).getSource() : null;
}
