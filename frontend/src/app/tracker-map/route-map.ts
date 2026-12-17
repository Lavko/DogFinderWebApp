import { ChangeDetectionStrategy, Component, effect, ElementRef, input, signal, viewChild } from '@angular/core';
import { circleMarker, latLngBounds, Map, polyline, tileLayer, type LatLngTuple } from 'leaflet';
import { RoutePoint } from '../tracker-history/tracker-history';
import { configuredTileProvider } from './tile-provider';

@Component({
  selector: 'app-route-map',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <figure>
      <div #canvas class="map" role="region" aria-label="Recorded route map"></div>
      <figcaption>
        @if (provider; as tiles) {
          <a [href]="tiles.attributionUrl">{{ tiles.attribution }}</a>
        } @else {
          <span>Map tiles are disabled in this build.</span>
        }
        @if (tileError()) {
          <span role="status">Map tiles are unavailable. The route and timestamps are still available.</span>
        }
      </figcaption>
    </figure>
  `,
  styles: `
    figure { margin: 0; }
    .map {
      block-size: clamp(20rem, 55vh, 40rem);
      background: var(--p-surface-100);
      border-radius: var(--p-content-border-radius);
      isolation: isolate;
    }
    figcaption {
      display: flex;
      flex-wrap: wrap;
      gap: .5rem 1rem;
      padding-block: .5rem;
      font-size: .875rem;
    }
    a { color: var(--p-primary-color); }
  `,
})
export class RouteMap {
  readonly points = input.required<readonly RoutePoint[]>();
  protected readonly provider = configuredTileProvider();
  protected readonly tileError = signal(false);
  private readonly canvas = viewChild.required<ElementRef<HTMLDivElement>>('canvas');

  constructor() {
    effect(onCleanup => {
      const element = this.canvas().nativeElement;
      const coordinates = routeCoordinates(this.points());
      if (!coordinates.length) return;

      this.tileError.set(false);
      const map = new Map(element, { attributionControl: false, maxZoom: this.provider?.maxZoom ?? 19 });
      const color = getComputedStyle(element).getPropertyValue('--route-color').trim();
      const last = coordinates.length - 1;

      const start = coordinates[0];
      const end = coordinates[last];
      const sharedEndpoint = last > 0 && start[0] === end[0] && start[1] === end[1];

      if (last > 0) {
        polyline(coordinates, { color, weight: 4, className: 'recorded-route' }).addTo(map);
      }
      if (last > 0 && !sharedEndpoint) {
        circleMarker(start, { color, radius: 6, className: 'route-start' })
          .bindTooltip('Start').addTo(map);
      }
      const latestMarker = circleMarker(end, { color, radius: 8, fillOpacity: 1, className: 'route-latest' });
      if (sharedEndpoint) {
        latestMarker.bindTooltip('Start and end · latest fix', {
          permanent: true, direction: 'top', offset: [0, -8],
        });
      } else {
        latestMarker.bindTooltip(last > 0 ? 'End · latest fix' : 'Latest fix');
      }
      latestMarker.addTo(map);

      const fit = () => map.fitBounds(latLngBounds(coordinates), { padding: [24, 24], maxZoom: 16, animate: false });
      fit();
      if (this.provider) {
        tileLayer(this.provider.url, {
          maxZoom: this.provider.maxZoom,
          referrerPolicy: 'strict-origin-when-cross-origin',
          updateWhenIdle: true,
        }).on('tileerror', () => this.tileError.set(true)).addTo(map);
      }
      const resize = new ResizeObserver(() => {
        map.invalidateSize({ pan: false });
      });
      resize.observe(element);
      onCleanup(() => {
        resize.disconnect();
        map.remove();
      });
    });
  }
}

function routeCoordinates(points: readonly RoutePoint[]): LatLngTuple[] {
  let previousLongitude = points[0]?.longitude ?? 0;
  return points.map(({ latitude, longitude }) => {
    // Keep consecutive fixes in the nearest world copy when crossing the dateline.
    previousLongitude = longitude + 360 * Math.round((previousLongitude - longitude) / 360);
    return [latitude, previousLongitude];
  });
}
