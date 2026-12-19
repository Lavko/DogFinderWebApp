import { ChangeDetectionStrategy, Component, computed, effect, HostListener, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { HistoryRange } from '../tracker-history/history-range';
import { HistoryState, TrackerHistory } from '../tracker-history/tracker-history';
import { map } from 'rxjs';
import { SessionState } from '../authentication/session-state';
import { AssignedTrackers } from './assigned-trackers';
import { MeasurementTimePipe } from './measurement-time.pipe';
import { RouteMap } from './route-map';

type RangeChoice = Extract<HistoryRange, string> | 'custom';

@Component({
  selector: 'app-tracker-map',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MeasurementTimePipe, FormsModule, RouterLink, ButtonModule, InputTextModule, SelectModule, RouteMap],
  providers: [TrackerHistory, AssignedTrackers],
  templateUrl: './tracker-map.html',
  styleUrl: './tracker-map.css',
})
export class TrackerMap {
  private readonly history = inject(TrackerHistory);
  private readonly sessions = inject(SessionState);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  protected readonly auth = this.sessions.state;
  protected readonly assignments = inject(AssignedTrackers).state;
  protected readonly trackerId = toSignal(this.route.paramMap.pipe(map(params => params.get('trackerId'))),
    { initialValue: this.route.snapshot.paramMap.get('trackerId') });
  private readonly denied = signal<{ accountId: string; ids: readonly string[] } | null>(null);
  protected readonly trackerIds = computed(() => {
    const auth = this.auth();
    const assignments = this.assignments();
    if (auth.kind !== 'authenticated' || assignments.kind !== 'ready' || assignments.session !== auth.session) return null;
    const denied = this.denied();
    return assignments.trackerIds.filter(id => denied?.accountId !== auth.session.id || !denied.ids.includes(id));
  });
  private readonly selection = computed(() => {
    const auth = this.auth();
    const trackerId = this.trackerId();
    return auth.kind === 'authenticated' && trackerId && this.trackerIds()?.includes(trackerId)
      ? { accountId: auth.session.id, trackerId } : null;
  }, { equal: (a, b) => a?.accountId === b?.accountId && a?.trackerId === b?.trackerId });
  protected readonly selected = computed(() => this.selection()?.trackerId ?? null);
  private readonly loadedFor = signal<{ accountId: string; trackerId: string } | null>(null);
  protected readonly state = computed<HistoryState>(() => {
    const selected = this.selection();
    const loaded = this.loadedFor();
    return selected && loaded && selected.accountId === loaded.accountId && selected.trackerId === loaded.trackerId
      ? this.history.state() : { kind: 'idle' };
  });
  protected readonly range = signal<RangeChoice>('24h');
  protected readonly listOpen = signal(false);
  protected readonly latest = computed(() => {
    const state = this.state();
    return state.kind === 'data' ? state.points.at(-1) : undefined;
  });
  protected readonly ranges: { label: string; value: RangeChoice }[] = [
    { label: 'Last 5 minutes', value: '5m' },
    { label: 'Last 15 minutes', value: '15m' },
    { label: 'Last hour', value: '1h' },
    { label: 'Last 4 hours', value: '4h' },
    { label: 'Last 24 hours', value: '24h' },
    { label: 'Last 7 days', value: '7d' },
    { label: 'Custom range', value: 'custom' },
  ];

  constructor() {
    this.sessions.refresh();

    effect(() => {
      const selection = this.selection();
      this.history.clear();
      this.loadedFor.set(selection);
      this.listOpen.set(false);
      if (selection) this.selectRange('24h');
    });

    effect(() => {
      const available = this.trackerIds();
      if (!this.trackerId() && available?.length) {
        void this.router.navigate(['/trackers', available[0], 'map'], { replaceUrl: true });
      }
    });

    effect(() => {
      if (this.assignments().kind === 'unauthorized' || this.state().kind === 'unauthorized') {
        this.sessions.invalidate();
        return;
      }
      const selection = this.selection();
      if (selection && this.state().kind === 'unavailable') {
        const denied = this.denied();
        const ids = denied?.accountId === selection.accountId ? denied.ids : [];
        this.denied.set({ accountId: selection.accountId, ids: [...ids, selection.trackerId] });
      }
    });
  }

  @HostListener('document:visibilitychange')
  protected recheckVisibleSession(): void {
    if (document.visibilityState === 'visible') this.refreshTrackers();
  }

  protected refreshTrackers(): void {
    this.history.clear();
    this.denied.set(null);
    this.sessions.refresh();
  }

  protected changeTracker(id: string): void {
    if (!this.trackerIds()?.includes(id) || id === this.trackerId()) return;
    this.history.clear();
    this.listOpen.set(false);
    void this.router.navigate(['/trackers', id, 'map']);
  }

  protected logout(): void {
    this.history.clear();
    this.sessions.logout();
  }

  protected selectRange(range: RangeChoice): void {
    this.range.set(range);
    this.listOpen.set(false);
    const tracker = this.selected();
    if (range === 'custom' || !tracker) {
      this.history.clear();
    } else {
      this.history.load(tracker, range);
    }
  }

  protected editCustom(): void {
    this.listOpen.set(false);
    this.history.clear();
  }

  protected applyCustom(event: Event, from: string, to: string): void {
    event.preventDefault();
    const tracker = this.selected();
    if (tracker) this.history.load(tracker, { from: localDate(from), to: localDate(to) });
  }

  protected refreshRoute(): void {
    this.listOpen.set(false);
    if (this.range() === 'custom') this.history.refresh();
    else this.selectRange(this.range());
  }

  protected retry(): void {
    this.history.retry();
  }

}

function localDate(value: string): Date {
  const date = new Date(value);
  const fields = [date.getFullYear(), date.getMonth() + 1, date.getDate(), date.getHours(), date.getMinutes()];
  const expected = value.split(/[-T:]/).map(Number);
  // Reject invalid dates and times skipped by a daylight-saving transition.
  return expected.length === fields.length && fields.every((field, index) => field === expected[index])
    ? date
    : new Date(NaN);
}
