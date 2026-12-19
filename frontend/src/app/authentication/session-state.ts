import { HttpErrorResponse, HttpXsrfTokenExtractor } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { catchError, concat, map, of, startWith, Subject, switchMap, timer, type Observable } from 'rxjs';
import { AuthenticationService, type AccountSession, type Credentials } from '../../../generated/tracking';

type Request =
  | { kind: 'refresh' | 'logout' | 'invalidate' }
  | { kind: 'login' | 'register'; credentials: Credentials };

export type AuthState =
  | { kind: 'idle' | 'loading' | 'anonymous' }
  | { kind: 'authenticated'; session: AccountSession }
  | { kind: 'error'; message: string };

@Injectable({ providedIn: 'root' })
export class SessionState {
  private readonly client = inject(AuthenticationService);
  private readonly xsrf = inject(HttpXsrfTokenExtractor);
  private readonly commands = new Subject<Request>();

  readonly state = toSignal(this.commands.pipe(
    switchMap(command => this.execute(command).pipe(
      switchMap(session => session ? this.untilExpiry(session) : of<AuthState>({ kind: 'anonymous' })),
      startWith<AuthState>({ kind: 'loading' }),
      catchError((error: unknown) => of(failure(command.kind, error))),
    )),
  ), { initialValue: { kind: 'idle' } as AuthState });

  refresh(): void {
    this.commands.next({ kind: 'refresh' });
  }

  login(credentials: Credentials): void {
    this.commands.next({ kind: 'login', credentials });
  }

  register(credentials: Credentials): void {
    this.commands.next({ kind: 'register', credentials });
  }

  logout(): void {
    this.commands.next({ kind: 'logout' });
  }

  invalidate(): void {
    this.commands.next({ kind: 'invalidate' });
  }

  private execute(command: Request): Observable<AccountSession | null> {
    if (command.kind === 'invalidate') return of(null);
    if (command.kind === 'refresh') {
      return this.client.getSession('body', false, { transferCache: false });
    }
    return this.client.getCsrfToken('body', false, { transferCache: false }).pipe(
      switchMap(() => {
        const token = this.xsrf.getToken();
        if (!token) throw new Error('Antiforgery token unavailable.');
        if (command.kind === 'logout') {
          return this.client.logout(token, 'body', false, { transferCache: false }).pipe(map(() => null));
        }
        if (command.kind === 'register') {
          return this.client.register(token, command.credentials, 'body', false, { transferCache: false });
        }
        if (command.kind === 'login') {
          return this.client.login(token, command.credentials, 'body', false, { transferCache: false });
        }
        return of(null);
      }),
    );
  }

  private untilExpiry(session: AccountSession): Observable<AuthState> {
    const remaining = Date.parse(session.expiresAt) - Date.now();
    if (!Number.isFinite(remaining) || remaining <= 0) return of({ kind: 'anonymous' });
    return concat(of<AuthState>({ kind: 'authenticated', session }),
      // A skewed browser clock can exceed the platform's maximum timer delay.
      timer(Math.min(remaining, 2_147_483_647)).pipe(switchMap(() => this.untilExpiry(session))));
  }
}

function failure(kind: Request['kind'], error: unknown): AuthState {
  const status = error instanceof HttpErrorResponse ? error.status : 0;
  if (status === 401 && (kind === 'refresh' || kind === 'logout')) return { kind: 'anonymous' };
  if (status === 401 && kind === 'login') return { kind: 'error', message: 'Email or password is incorrect.' };
  if (status === 409 && kind === 'register') return { kind: 'error', message: 'Account already exists. Use your original sign-in method.' };
  if (status === 400) return { kind: 'error', message: 'Check the information and try again.' };
  if (status === 429) return { kind: 'error', message: 'Too many attempts. Try again later.' };
  return { kind: 'error', message: 'Account service is unavailable. Try again.' };
}
