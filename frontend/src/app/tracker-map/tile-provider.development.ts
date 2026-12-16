import { TileProvider } from './tile-provider.types';

export function configuredTileProvider(): TileProvider | null {
  return {
    url: 'https://tile.openstreetmap.org/{z}/{x}/{y}.png',
    attribution: '© OpenStreetMap contributors',
    attributionUrl: 'https://www.openstreetmap.org/copyright',
    maxZoom: 19,
  };
}
