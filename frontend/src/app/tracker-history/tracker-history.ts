import { HttpErrorResponse } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { catchError, defer, EMPTY, expand, of, reduce, startWith, Subject, switchMap } from 'rxjs';
import { TrackingService } from '../../../generated/tracking';
import { HistoryRange, resolveBounds, UtcBounds } from './history-range';

export interface RoutePoint {
  readonly latitude: number;
  readonly longitude: number;
  readonly recordedAtUtc: string;
}

export type HistoryState =
  | { readonly kind: 'idle' | 'loading' | 'empty-range' | 'no-history' | 'unavailable' | 'unauthorized' | 'access-denied' | 'invalid-range' }
  | { readonly kind: 'data'; readonly points: readonly RoutePoint[] }
  | { readonly kind: 'error' };

interface Selection extends UtcBounds {
  readonly trackerId: string;
}

@Injectable()
export class TrackerHistory {
  private readonly client = inject(TrackingService);
  private readonly requests = new Subject<Selection | null | undefined>();
  private selection: Selection | null = null;

  readonly state = toSignal(this.requests.pipe(
    switchMap(selection => selection
      ? this.read(selection).pipe(
        startWith<HistoryState>({ kind: 'loading' }),
        catchError((error: unknown) => of(failureState(error))),
      )
      : of<HistoryState>({ kind: selection === null ? 'invalid-range' : 'idle' })),
  ), { initialValue: { kind: 'idle' } as HistoryState });

  load(trackerId: string, range: HistoryRange = '24h'): void {
    const bounds = resolveBounds(range);
    this.selection = bounds ? { trackerId, ...bounds } : null;
    this.requests.next(this.selection);
  }

  clear(): void {
    this.selection = null;
    this.requests.next(undefined);
  }

  retry(): void {
    if (this.selection && this.state().kind === 'error') {
      this.requests.next(this.selection);
    }
  }

  refresh(): void {
    if (this.selection) this.requests.next(this.selection);
  }

  private read({ trackerId, from, to }: Selection) {
    const fetch = (cursor?: string) => this.client.getTrackerPositions(
      trackerId, from, to, undefined, cursor, 'body', false, { transferCache: false },
    );

    return defer(() => {
      const seenCursors = new Set<string>();
      const points: RoutePoint[] = [];
      return fetch().pipe(
        expand(page => {
          const cursor = page.nextCursor;
          if (cursor === null) {
            return EMPTY;
          }
          if (!cursor || seenCursors.has(cursor)) {
            throw new Error('Invalid continuation cursor.');
          }
          seenCursors.add(cursor);
          return fetch(cursor);
        }, 1),
        reduce((state: HistoryState, page): HistoryState => {
          for (const point of page.positions) {
            points.push({
              latitude: point.latitude,
              longitude: point.longitude,
              recordedAtUtc: point.recordedAt,
            });
          }
          if (points.length > 0) {
            return { kind: 'data', points };
          }
          return page.hasRecordedPositions ? { kind: 'empty-range' } : state;
        }, { kind: 'no-history' }),
      );
    });
  }
}

function failureState(error: unknown): HistoryState {
  // Use the HTTP status and keep server-provided details out of feature state.
  if (error instanceof HttpErrorResponse) {
    if (error.status === 401) return { kind: 'unauthorized' };
    if (error.status === 403) {
      return { kind: 'access-denied' };
    }
    if (error.status === 404) {
      return { kind: 'unavailable' };
    }
  }
  return { kind: 'error' };
}
