import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { Tag } from 'primeng/tag';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, Tag],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <router-outlet #outlet="outlet" />
    @if (!outlet.isActivated) {
      <p-tag value="DogFinder" />
    }
  `,
})
export class App {}
