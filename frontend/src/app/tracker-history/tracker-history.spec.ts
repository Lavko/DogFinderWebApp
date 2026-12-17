import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { appConfig } from '../app.config';
import { HistoryRange } from './history-range';
import { TrackerHistory } from './tracker-history';

const first = { latitude: 0, longitude: 0, recordedAt: '2026-01-01T10:00:00.1234566Z' };
const second = { latitude: 1, longitude: -2, recordedAt: '2026-01-01T10:00:00.1234567Z' };
const page = (positions = [first], nextCursor: string | null = null) => ({
  positions, nextCursor, hasRecordedPositions: true,
});

describe('Tracker history', () => {
  let history: TrackerHistory;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [appConfig.providers, provideHttpClientTesting(), TrackerHistory],
    });
    history = TestBed.inject(TrackerHistory);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    vi.restoreAllMocks();
    http.expectNone(request => request.method !== 'GET');
    http.verify();
  });

  function query(read: TestRequest) {
    return new URL(read.request.urlWithParams, 'http://localhost').searchParams;
  }

  function expectRead(id = 'A', cursor?: string) {
    return http.expectOne(request => request.method === 'GET'
      && request.url === `/api/trackers/${id}/positions`
      && new URL(request.urlWithParams, 'http://localhost').searchParams.get('cursor') === (cursor ?? null));
  }

  it.each<[HistoryRange, number]>([
    ['5m', 5], ['15m', 15], ['1h', 60], ['4h', 240], ['24h', 1440], ['7d', 10080],
  ])('uses one clock reading for the %s preset', (preset, minutes) => {
    const now = new Date('2026-01-02T03:04:05.678Z');
    const clock = vi.spyOn(Date, 'now').mockReturnValue(now.getTime());
    history.load('A', preset);
    expect(clock).toHaveBeenCalledTimes(1);
    const read = expectRead();
    expect(query(read).get('from')).toBe(new Date(now.getTime() - minutes * 60_000).toISOString());
    expect(query(read).get('to')).toBe(now.toISOString());
    read.flush(page());
  });

  it('converts custom offsets to UTC and rejects invalid intervals without HTTP', () => {
    const from = new Date('2026-01-01T11:00:00+02:00');
    const to = new Date('2026-01-01T13:00:00+02:00');
    history.load('A', { from, to });
    const read = expectRead();
    expect(query(read).get('from')).toBe('2026-01-01T09:00:00.000Z');
    expect(query(read).get('to')).toBe('2026-01-01T11:00:00.000Z');
    read.flush(page());
    for (const invalid of [{ from: to, to: from }, { from, to: from },
      { from, to: new Date('2026-01-08T11:00:00Z') }, { from: new Date(NaN), to }]) {
      history.load('A', invalid);
      expect(history.state()).toEqual({ kind: 'invalid-range' });
    }
  });

  it('publishes the whole route in server order and preserves timestamp precision', () => {
    expect(history.state().kind).toBe('idle');
    history.load('A');
    const initial = expectRead();
    initial.flush(page([first], 'one+two'));
    expect(history.state().kind).toBe('loading');
    const next = expectRead('A', 'one+two');
    for (const name of ['from', 'to']) {
      expect(query(next).get(name)).toBe(query(initial).get(name));
    }
    next.flush(page([second]));
    expect(history.state()).toEqual({
      kind: 'data',
      points: [
        { latitude: 0, longitude: 0, recordedAtUtc: first.recordedAt },
        { latitude: 1, longitude: -2, recordedAtUtc: second.recordedAt },
      ],
    });
  });

  it('restarts from page one with identical default 24h bounds after a failure', () => {
    const clock = vi.spyOn(Date, 'now').mockReturnValue(Date.parse('2026-01-02T00:00:00Z'));
    history.load('A');
    const initial = expectRead();
    expect(query(initial).get('from')).toBe('2026-01-01T00:00:00.000Z');
    initial.flush(page([first], 'next'));
    expectRead('A', 'next').flush({ title: 'Unexpected server error', status: 500 }, {
      status: 500, statusText: 'Error', headers: { 'Content-Type': 'application/problem+json' },
    });
    expect(history.state()).toEqual({ kind: 'error' });
    clock.mockReturnValue(Date.parse('2026-01-05T00:00:00Z'));
    history.retry();
    expect(history.state().kind).toBe('loading');
    const retried = expectRead();
    expect(retried.request.urlWithParams).toBe(initial.request.urlWithParams);
    retried.flush(page([second]));
    expect(history.state()).toEqual({
      kind: 'data', points: [{ latitude: 1, longitude: -2, recordedAtUtc: second.recordedAt }],
    });
  });

  it.each([[true, 'empty-range'], [false, 'no-history']])(
    'represents an empty page with hasRecordedPositions=%s as %s',
    (hasRecordedPositions, kind) => {
      history.load('A');
      expectRead().flush({ positions: [], hasRecordedPositions, nextCursor: null });
      expect(history.state()).toEqual({ kind });
    },
  );

  it.each([[401, 'access-denied'], [403, 'access-denied'], [404, 'unavailable']] as const)(
    'clears coordinates on HTTP %i',
    (status, kind) => {
      history.load('A');
      expectRead().flush(page());
      expect(history.state().kind).toBe('data');
      history.load('B');
      expect(history.state()).toEqual({ kind: 'loading' });
      expectRead('B').flush({ title: 'Unavailable', status }, { status, statusText: 'Unavailable' });
      expect(history.state()).toEqual({ kind });
    },
  );

  it('cancels a partial sequence on tracker change and discards late responses on filter change', () => {
    history.load('A');
    expectRead().flush(page([first], 'next'));
    const oldPage = expectRead('A', 'next');
    history.load('B');
    expect(oldPage.cancelled).toBe(true);
    const oldFilter = expectRead('B');
    history.load('B', '15m');
    expect(oldFilter.cancelled).toBe(true);
    expectRead('B').flush(page([second]));
    expect(() => oldPage.flush(page())).toThrow();
    expect(() => oldFilter.flush(page())).toThrow();
    expect(history.state()).toEqual({
      kind: 'data', points: [{ latitude: 1, longitude: -2, recordedAtUtc: second.recordedAt }],
    });
  });

  it('clears and cancels a read while the user edits a custom range', () => {
    history.load('A');
    expectRead().flush(page([first], 'next'));
    const next = expectRead('A', 'next');
    history.clear();
    expect(next.cancelled).toBe(true);
    expect(history.state()).toEqual({ kind: 'idle' });
    history.retry();
    http.expectNone(() => true);
  });

  it('stops a repeated cursor without exposing a partial route', () => {
    history.load('A');
    expectRead().flush(page([first], 'next'));
    expectRead('A', 'next').flush(page([second], 'next'));
    expect(history.state()).toEqual({ kind: 'error' });
  });
});
