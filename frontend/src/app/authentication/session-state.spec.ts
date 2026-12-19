import { HttpXsrfTokenExtractor } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { appConfig } from '../app.config';
import { SessionState } from './session-state';

const credentials = { email: 'synthetic@example.test', password: 'synthetic long passphrase' };
const session = {
  id: '1080cd13-21a3-4f26-9d26-eef7b0a65bac',
  email: credentials.email,
  emailConfirmed: false,
  role: 'User',
  expiresAt: '2026-01-15T12:00:00Z',
};

describe('Application session state', () => {
  let state: SessionState;
  let http: HttpTestingController;

  beforeEach(() => {
    vi.useFakeTimers();
    vi.setSystemTime(new Date('2026-01-15T10:00:00Z'));
    TestBed.configureTestingModule({
      providers: [appConfig.providers, provideHttpClientTesting(),
        { provide: HttpXsrfTokenExtractor, useValue: { getToken: () => 'synthetic-token' } }],
    });
    state = TestBed.inject(SessionState);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
    vi.useRealTimers();
  });

  function csrf() {
    http.expectOne({ method: 'GET', url: '/api/auth/csrf' })
      .flush(null, { status: 204, statusText: 'No Content' });
  }

  it('registers, restores on refresh and invalidates local state on logout', () => {
    state.register(credentials);
    csrf();
    const register = http.expectOne({ method: 'POST', url: '/api/auth/register' });
    expect(register.request.headers.get('X-XSRF-TOKEN')).toBe('synthetic-token');
    expect(register.request.body).toEqual(credentials);
    register.flush(session, { status: 201, statusText: 'Created' });
    expect(state.state()).toEqual({ kind: 'authenticated', session });

    state.refresh();
    http.expectOne({ method: 'GET', url: '/api/auth/session' }).flush(session);
    expect(state.state()).toEqual({ kind: 'authenticated', session });
    state.logout();
    expect(state.state()).toEqual({ kind: 'loading' });
    csrf();
    http.expectOne({ method: 'POST', url: '/api/auth/logout' })
      .flush(null, { status: 204, statusText: 'No Content' });
    expect(state.state()).toEqual({ kind: 'anonymous' });
  });

  it('handles invalid credentials, collision and absent session without exposing server details', () => {
    state.login(credentials);
    csrf();
    http.expectOne('/api/auth/login').flush({ title: 'server detail' }, { status: 401, statusText: 'Unauthorized' });
    expect(state.state()).toEqual({ kind: 'error', message: 'Email or password is incorrect.' });

    state.register(credentials);
    csrf();
    http.expectOne('/api/auth/register').flush(null, { status: 409, statusText: 'Conflict' });
    expect(state.state()).toMatchObject({ kind: 'error', message: 'Account already exists. Use your original sign-in method.' });

    state.refresh();
    http.expectOne('/api/auth/session').flush(null, { status: 401, statusText: 'Unauthorized' });
    expect(state.state()).toEqual({ kind: 'anonymous' });
  });

  it('keeps an authenticated snapshot when the browser clock is far behind the server', () => {
    state.refresh();
    http.expectOne('/api/auth/session').flush({ ...session, expiresAt: '2026-12-01T10:00:00Z' });
    vi.advanceTimersByTime(1000);
    expect(state.state().kind).toBe('authenticated');
  });

  it('clears expired sessions and cancels pending reads on logout', () => {
    state.refresh();
    http.expectOne('/api/auth/session').flush({ ...session, expiresAt: '2026-01-15T10:00:01Z' });
    expect(state.state().kind).toBe('authenticated');
    vi.advanceTimersByTime(1000);
    expect(state.state()).toEqual({ kind: 'anonymous' });

    state.refresh();
    const pending = http.expectOne('/api/auth/session');
    state.logout();
    expect(pending.cancelled).toBe(true);
    csrf();
    http.expectOne('/api/auth/logout').flush(null, { status: 401, statusText: 'Unauthorized' });
    expect(state.state()).toEqual({ kind: 'anonymous' });
  });
});
