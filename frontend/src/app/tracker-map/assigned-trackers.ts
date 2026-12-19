import { HttpErrorResponse } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { catchError, map, of, startWith, switchMap } from 'rxjs';
import { AccountSession, TrackingService } from '../../../generated/tracking';
import { SessionState } from '../authentication/session-state';

type AssignmentState =
  | { kind: 'idle' | 'loading' | 'error' | 'unauthorized' }
  | { kind: 'ready'; session: AccountSession; trackerIds: readonly string[] };

@Injectable()
export class AssignedTrackers {
  private readonly client = inject(TrackingService);
  private readonly sessions = inject(SessionState);

  readonly state = toSignal(toObservable(this.sessions.state).pipe(
    switchMap(auth => auth.kind === 'authenticated'
      ? this.client.getAssignedTrackers('body', false, { transferCache: false }).pipe(
        map((trackers): AssignmentState => ({
          kind: 'ready', session: auth.session, trackerIds: trackers.map(tracker => tracker.id),
        })),
        startWith<AssignmentState>({ kind: 'loading' }),
        catchError((error: unknown) => of<AssignmentState>({
          kind: error instanceof HttpErrorResponse && error.status === 401 ? 'unauthorized' : 'error',
        })),
      )
      : of<AssignmentState>({ kind: 'idle' })),
  ), { initialValue: { kind: 'idle' } as AssignmentState });
}
