import { ChangeDetectionStrategy, Component, effect, inject } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { SessionState } from './session-state';

@Component({
  selector: 'app-auth-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, RouterLink, ButtonModule, InputTextModule],
  templateUrl: './auth-page.html',
  styleUrl: './auth-page.css',
})
export class AuthPage {
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly sessions = inject(SessionState);
  protected readonly mode = this.route.snapshot.data['mode'] as 'sign-in' | 'register' | 'account';
  protected readonly providerError = providerMessage(this.route.snapshot.queryParamMap.get('error'));
  protected readonly state = this.sessions.state;
  protected readonly form = inject(FormBuilder).nonNullable.group({
    email: ['', [Validators.required, Validators.email, Validators.maxLength(256)]],
    password: ['', [Validators.required, Validators.minLength(15), Validators.maxLength(128)]],
  });

  constructor() {
    this.sessions.refresh();
    effect(() => {
      if (this.mode !== 'account' && this.state().kind === 'authenticated') {
        this.form.reset();
        void this.router.navigate(['/account'], { replaceUrl: true });
      }
    });
  }

  protected submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    if (this.state().kind === 'loading') return;
    const credentials = this.form.getRawValue();
    if (this.mode === 'register') {
      this.sessions.register(credentials);
    } else {
      this.sessions.login(credentials);
    }
  }

  protected refresh(): void {
    this.sessions.refresh();
  }

  protected logout(): void {
    this.sessions.logout();
  }
}

function providerMessage(error: string | null): string {
  switch (error) {
    case 'email_collision': return 'This email is already in use. Sign in with your original method.';
    case 'provider_cancelled': return 'Sign-in was cancelled.';
    case 'provider_failed': return 'Provider sign-in could not be completed. Try again.';
    case 'provider_unavailable': return 'This sign-in provider is not configured.';
    default: return '';
  }
}
