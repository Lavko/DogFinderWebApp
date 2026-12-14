# DogFinderApp

Use Node.js 24.15.0 or a newer 24.x release and npm 11. Run commands from `frontend/`.

## Local development

```sh
npm ci
npm start
```

Open http://localhost:4200/. The standalone Angular shell displays a DogFinder
tag styled with the PrimeNG Aura preset. No API or database is required.
The router has no application routes yet. Issue #5 adds the landing page.

## Validation

```sh
npm ci
npm run lint
npm run test:ci
npm run build
```

ESLint checks TypeScript and Angular templates. The Angular test builder runs
Vitest with jsdom. Use `npm test` for watch mode. The production build writes
static files to `dist/DogFinderApp/browser/`.

## Local PrimeNG license

For licensed local development, create the ignored file `frontend/prime-license.local.ts`:

```ts
export const primeLicense = 'YOUR_DEVELOPMENT_KEY';
```

Run `npm start -- --configuration local` on localhost. Angular substitutes this
file only for the local configuration. Anyone with access to that development
server can read the key. Never publish its output or commit the file.

The default start, tests and production build do not require this file.
Without a key, PrimeUI may display a license warning. Configure deployment
licensing separately before publishing the application.
