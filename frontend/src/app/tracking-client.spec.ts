import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { provideApi, TrackingService } from '../../generated/tracking';

describe('Generated tracking client', () => {
  const path = '/api/trackers/TRK-001/positions';
  const from = '2026-12-01T10:00:00.1234567Z';
  const to = '2026-12-02T00:00:00Z';
  let client: TrackingService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideApi('')],
    });
    client = TestBed.inject(TrackingService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it.each([true, false])('preserves empty pages with history=%s', async hasRecordedPositions => {
    const response = firstValueFrom(client.getTrackerPositions('TRK-001', from, to));
    const request = http.expectOne(req => req.method === 'GET' && req.url === path);
    const query = new URL(request.request.urlWithParams, 'http://localhost').searchParams;
    expect(query.get('from')).toBe(from);
    expect(query.get('to')).toBe(to);
    expect(query.has('cursor')).toBe(false);
    const page = { positions: [], hasRecordedPositions, nextCursor: null };
    request.flush(page);
    expect(await response).toEqual(page);
  });

  it('encodes the opaque cursor without losing special characters', async () => {
    const cursor = 'a+b/c=d&f';
    const response = firstValueFrom(client.getTrackerPositions('TRK-001', from, to, 5000, cursor));
    const request = http.expectOne(req => req.url === path);
    const query = new URL(request.request.urlWithParams, 'http://localhost').searchParams;
    expect(query.get('limit')).toBe('5000');
    expect(query.get('cursor')).toBe(cursor);
    request.flush({ positions: [], hasRecordedPositions: true, nextCursor: null });
    await response;
  });

  it.each([201, 200])('supports a bodyless device response with status %i', async status => {
    const fix = { latitude: 0, longitude: 0, recordedAt: from, speed: null };
    const response = firstValueFrom(client.createTrackerPosition('TRK-001', fix, 'response'));
    const request = http.expectOne({ method: 'POST', url: path });
    expect(request.request.body).toEqual(fix);
    request.flush(null, { status, statusText: status === 201 ? 'Created' : 'OK' });
    expect((await response).status).toBe(status);
  });

  it('passes the device conflict ProblemDetails through to the caller', async () => {
    const fix = { latitude: 0, longitude: 0, recordedAt: from, speed: 0 };
    const response = firstValueFrom(client.createTrackerPosition('TRK-001', fix));
    const problem = { title: 'Conflicting measurement', status: 409 };
    http.expectOne({ method: 'POST', url: path }).flush(problem, {
      status: 409,
      statusText: 'Conflict',
      headers: { 'Content-Type': 'application/problem+json' },
    });
    await expect(response).rejects.toMatchObject({ status: 409, error: problem });
  });
});
