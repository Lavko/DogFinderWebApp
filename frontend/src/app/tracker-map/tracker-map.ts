import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { HistoryRange } from '../tracker-history/history-range';
import { TrackerHistory } from '../tracker-history/tracker-history';
import { MeasurementTimePipe } from './measurement-time.pipe';
import { RouteMap } from './route-map';

type RangeChoice = Extract<HistoryRange, string> | 'custom';

@Component({
  selector: 'app-tracker-map',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MeasurementTimePipe, FormsModule, RouterLink, ButtonModule, InputTextModule, SelectModule, RouteMap],
  providers: [TrackerHistory],
  templateUrl: './tracker-map.html',
  styleUrl: './tracker-map.css',
})
export class TrackerMap {
  private readonly history = inject(TrackerHistory);
  protected readonly state = this.history.state;
  protected readonly trackerId = signal('');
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
    inject(ActivatedRoute).paramMap.pipe(takeUntilDestroyed()).subscribe(params => {
      this.trackerId.set(params.get('trackerId') ?? '');
      this.selectRange('24h');
    });
  }

  protected selectRange(range: RangeChoice): void {
    this.range.set(range);
    this.listOpen.set(false);
    if (range === 'custom') {
      this.history.clear();
    } else {
      this.history.load(this.trackerId(), range);
    }
  }

  protected editCustom(): void {
    this.listOpen.set(false);
    this.history.clear();
  }

  protected applyCustom(event: Event, from: string, to: string): void {
    event.preventDefault();
    this.history.load(this.trackerId(), { from: localDate(from), to: localDate(to) });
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
