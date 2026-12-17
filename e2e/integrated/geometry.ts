import { expect, type Locator } from '@playwright/test';

interface Coordinates {
  latitude: number;
  longitude: number;
}

export async function expectRouteGeometry(map: Locator, fixes: readonly Coordinates[]) {
  await expect(map.locator('.recorded-route')).toBeVisible();
  await expect(map.locator('.route-start')).toHaveCount(1);
  await expect(map.locator('.route-latest')).toHaveCount(1);
  await expect(map.locator('.leaflet-tile-loaded').first()).toBeVisible();

  const rendered = await map.evaluate(element => {
    const route = element.querySelector<SVGPathElement>('.recorded-route')!;
    const transform = route.getScreenCTM()!;
    const vertices = Array.from(route.getAttribute('d')!.matchAll(/[ML]\s*(-?\d+(?:\.\d+)?)\s+(-?\d+(?:\.\d+)?)/g),
      ([, x, y]) => {
        const point = new DOMPoint(Number(x), Number(y)).matrixTransform(transform);
        return { x: point.x, y: point.y };
      });
    const endpoints = ['.route-start', '.route-latest'].map(selector => {
      const { x, y, width, height } = element.querySelector(selector)!.getBoundingClientRect();
      return { x: x + width / 2, y: y + height / 2 };
    });
    const tile = element.querySelector<HTMLImageElement>('.leaflet-tile-loaded')!;
    const { left, top, width, height } = tile.getBoundingClientRect();
    const [zoom, column, row] = new URL(tile.src).pathname.slice(1, -4).split('/').map(Number);
    return { vertices, endpoints, tile: { left, top, width, height, zoom, column, row } };
  });

  // Use the rendered tile as an independent anchor for the Web Mercator projection.
  const tile = rendered.tile;
  const tilesPerAxis = 2 ** tile.zoom;
  const expected = fixes.map(({ latitude, longitude }) => {
    const radians = latitude * Math.PI / 180;
    const column = (longitude + 180) / 360 * tilesPerAxis;
    const row = (1 - Math.asinh(Math.tan(radians)) / Math.PI) / 2 * tilesPerAxis;
    return {
      x: tile.left + (column - tile.column) * tile.width,
      y: tile.top + (row - tile.row) * tile.height,
    };
  });

  expect(rendered.vertices).toHaveLength(expected.length);
  const targetPoints = [...expected, expected[0], expected.at(-1)!];
  const actualPoints = [...rendered.vertices, ...rendered.endpoints];
  for (const [index, target] of targetPoints.entries()) {
    const actual = actualPoints[index];
    const label = index < expected.length ? `route vertex ${index + 1}` : index === expected.length ? 'start marker' : 'latest marker';
    // Leaflet rounds projected points to device-independent pixels.
    expect(Math.hypot(actual.x - target.x, actual.y - target.y), label).toBeLessThan(2);
  }
}
