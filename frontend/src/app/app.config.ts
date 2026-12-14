import { ApplicationConfig, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideRouter } from '@angular/router';
import Aura from '@primeuix/themes/aura';
import { providePrimeNG } from 'primeng/config';
import { primeLicense } from './prime-license';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter([
      {
        path: '',
        pathMatch: 'full',
        loadComponent: () => import('./landing/landing').then(m => m.Landing),
      },
    ]),
    providePrimeNG({ license: primeLicense, theme: { preset: Aura } }),
  ],
};
