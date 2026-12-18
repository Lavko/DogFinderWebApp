import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ButtonModule } from 'primeng/button';

@Component({
  selector: 'app-landing',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, ButtonModule],
  template: `
    <main>
      <div class="welcome">
        <h1>Welcome to DogFinder!</h1>
        <div class="actions">
          <a pButton [routerLink]="['/trackers', trackerId, 'map']">Open tracker map</a>
          <a pButton routerLink="/account" severity="secondary">Sign in / Account</a>
        </div>
      </div>
    </main>
  `,
  styles: `
    main {
      display: grid;
      place-items: center;
      min-height: 100dvh;
      background: var(--landing-background);
      color: var(--landing-foreground);
    }

    .welcome {
      display: grid;
      justify-items: center;
      position: relative;
    }

    .actions {
      position: absolute;
      inset-block-start: calc(100% + 1.25rem);
      display: flex;
      flex-wrap: wrap;
      justify-content: center;
      gap: .75rem;
      width: 100%;
      max-width: 24rem;
    }

    a { white-space: nowrap; }

    h1 {
      margin: 0;
      font: 700 clamp(2rem, 5vw, 4rem) / 1.15 system-ui, sans-serif;
      text-align: center;
      text-wrap: balance;
      overflow-wrap: anywhere;
    }
  `,
})
export class Landing {
  protected readonly trackerId = 'TRK-001';
}
