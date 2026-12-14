import { ChangeDetectionStrategy, Component } from '@angular/core';

@Component({
  selector: 'app-landing',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: '<main><h1>Welcome to DogFinder!</h1></main>',
  styles: `
    main {
      display: grid;
      place-items: center;
      min-height: 100dvh;
      background: var(--landing-background);
      color: var(--landing-foreground);
    }

    h1 {
      margin: 0;
      font: 700 clamp(2rem, 5vw, 4rem) / 1.15 system-ui, sans-serif;
      text-align: center;
      text-wrap: balance;
      overflow-wrap: anywhere;
    }
  `,
})
export class Landing {}
