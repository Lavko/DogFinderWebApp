import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { appConfig } from '../app.config';
import { AuthState, SessionState } from '../authentication/session-state';
import { AssignedTrackers } from './assigned-trackers';

const first = {
  id: '1080cd13-21a3-4f26-9d26-eef7b0a65bac', email: 'first@example.test',
  role: 'User' as const, emailConfirmed: false, expiresAt: '2026-12-01T10:00:00Z',
};
const second = { ...first, id: '2080cd13-21a3-4f26-9d26-eef7b0a65bac', email: 'second@example.test' };

describe('Assigned tracker list', () => {
  let auth: ReturnType<typeof signal<AuthState>>;
  let assignments: AssignedTrackers;
  let http: HttpTestingController;

  beforeEach(() => {
    auth = signal<AuthState>({ kind: 'idle' });
    TestBed.configureTestingModule({
      providers: [appConfig.providers, provideHttpClientTesting(), AssignedTrackers,
        { provide: SessionState, useValue: { state: auth } }],
    });
    assignments = TestBed.inject(AssignedTrackers);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('cancels the former account list and clears membership on logout', () => {
    auth.set({ kind: 'authenticated', session: first });
    TestBed.tick();
    const old = http.expectOne({ method: 'GET', url: '/api/trackers' });
    auth.set({ kind: 'authenticated', session: second });
    TestBed.tick();
    expect(old.cancelled).toBe(true);
    http.expectOne('/api/trackers').flush([{ id: 'TRK-002' }]);
    expect(assignments.state()).toEqual({ kind: 'ready', session: second, trackerIds: ['TRK-002'] });
    auth.set({ kind: 'anonymous' });
    TestBed.tick();
    expect(assignments.state()).toEqual({ kind: 'idle' });
  });

  it('represents no assignments and an expired session separately', () => {
    auth.set({ kind: 'authenticated', session: first });
    TestBed.tick();
    http.expectOne('/api/trackers').flush([]);
    expect(assignments.state()).toEqual({ kind: 'ready', session: first, trackerIds: [] });
    auth.set({ kind: 'authenticated', session: { ...first } });
    TestBed.tick();
    http.expectOne('/api/trackers').flush({ status: 401 }, { status: 401, statusText: 'Unauthorized' });
    expect(assignments.state()).toEqual({ kind: 'unauthorized' });
  });
});
