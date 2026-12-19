import { provideHttpClient } from '@angular/common/http';
import { ApplicationConfig, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideRouter } from '@angular/router';
import Aura from '@primeuix/themes/aura';
import { providePrimeNG } from 'primeng/config';
import { provideApi } from '../../generated/tracking';
import { primeLicense } from './prime-license';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideHttpClient(),
    provideApi(''),
    provideRouter([
      {
        path: '',
        pathMatch: 'full',
        loadComponent: () => import('./landing/landing').then(m => m.Landing),
      },
      {
        path: 'sign-in',
        data: { mode: 'sign-in' },
        loadComponent: () => import('./authentication/auth-page').then(m => m.AuthPage),
      },
      {
        path: 'register',
        data: { mode: 'register' },
        loadComponent: () => import('./authentication/auth-page').then(m => m.AuthPage),
      },
      {
        path: 'account',
        data: { mode: 'account' },
        loadComponent: () => import('./authentication/auth-page').then(m => m.AuthPage),
      },
      {
        path: 'trackers',
        pathMatch: 'full',
        loadComponent: () => import('./tracker-map/tracker-map').then(m => m.TrackerMap),
      },
      {
        path: 'trackers/:trackerId/map',
        loadComponent: () => import('./tracker-map/tracker-map').then(m => m.TrackerMap),
      },
    ]),
    providePrimeNG({ license: primeLicense, theme: { preset: Aura } }),
  ],
};
