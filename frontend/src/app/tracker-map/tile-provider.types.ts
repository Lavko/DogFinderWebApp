export interface TileProvider {
  readonly url: string;
  readonly attribution: string;
  readonly attributionUrl: string;
  readonly maxZoom: number;
}
