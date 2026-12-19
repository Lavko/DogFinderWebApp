import { expect, test, type Page } from '@playwright/test';
import { tilePng, tileUrl } from '../tile-fixture';
import { signIn } from './auth-fixtures';
import { expectRouteGeometry } from './geometry';
import { coordinateSentinels, defaultBounds, fixedNow, first, latest, mapPath, middle, positions, positionsPath, tracker } from './fixtures';

const reads = '**/api/trackers/*/positions?*';
const trackerReads = `**${positionsPath(tracker)}?*`;
const map = (page: Page) => page.getByRole('region', { name: 'Recorded route map' });
const status = (page: Page) => page.getByRole('region', { name: 'Route status' }).getByRole('status');
const latestTime = (page: Page) => page.locator('time.latest');

test.beforeEach(async ({ page, baseURL }) => {
  await page.clock.setFixedTime(new Date(fixedNow));
  await signIn(page.request);
  // Disallow external requests even if the configured provider changes.
  await page.route('**/*', route =>
    new URL(route.request().url()).origin === baseURL ? route.continue() : route.abort(),
  );
  await page.route(tileUrl, route => route.fulfill({ contentType: 'image/png', body: tilePng }));
});

async function selectRange(page: Page, name: string) {
  const combo = page.getByRole('combobox', { name: 'Time range' });
  const listbox = page.getByRole('listbox', { includeHidden: true });
  await expect(listbox).toBeHidden();
  await combo.press('ArrowDown');
  await expect(combo).toHaveAttribute('aria-expanded', 'true');
  await expect(listbox).toBeVisible();

  const option = listbox.getByRole('option', { name, exact: true });
  const position = Number(await option.getAttribute('aria-posinset'));
  expect(position).toBeGreaterThan(0);
  const optionId = await option.getAttribute('id');
  expect(optionId).toBeTruthy();

  // Keyboard navigation avoids clicking an option while the overlay is animating.
  await combo.press('Home');
  for (let index = 1; index < position; index++) {
    await combo.press('ArrowDown');
  }
  await expect(combo).toHaveAttribute('aria-activedescendant', optionId!);
  await combo.press('Enter');
  await expect(combo).toHaveAttribute('aria-expanded', 'false');
  await expect(listbox).toBeHidden();
  await expect(combo).toHaveText(name);
}

async function applyCustom(page: Page, from: string, to: string) {
  await page.getByLabel('From (local time)').fill(from);
  await page.getByLabel('To (local time)').fill(to);
  await page.getByRole('button', { name: 'Apply range' }).click();
}

test('device fixes reach the map through SQL Server and real cursor pages', async ({ page }) => {
  const queries: URLSearchParams[] = [];
  const browserErrors: string[] = [];
  const consoleText: string[] = [];
  page.on('pageerror', error => browserErrors.push(error.message));
  page.on('console', message => consoleText.push(message.text()));

  // Lower only the page size. Both response bodies and continuation keys are real.
  await page.route(trackerReads, route => {
    expect(route.request().method()).toBe('GET');
    const url = new URL(route.request().url());
    queries.push(new URLSearchParams(url.search));
    url.searchParams.set('limit', '2');
    return route.continue({ url: url.href });
  });

  await page.goto('/');
  const link = page.getByRole('link', { name: 'Open tracker map' });
  await expect(link).toBeVisible();
  expect(queries).toHaveLength(0);
  await page.keyboard.press('Tab');
  await expect(link).toBeFocused();
  await page.keyboard.press('Enter');
  await expect(page).toHaveURL(mapPath());
  await expectRouteGeometry(map(page), positions);
  await expect(page.getByRole('link', { name: '© OpenStreetMap contributors' })).toBeVisible();
  await expect(latestTime(page)).toHaveAttribute('datetime', latest.recordedAt);
  await expect(latestTime(page)).toContainText('11:28:00.1234567 AM');

  await page.getByText('Show route timestamps').press('Enter');
  const times = page.getByRole('list').locator('time');
  await expect(times).toHaveCount(positions.length);
  for (const [index, fix] of positions.entries()) {
    await expect(times.nth(index)).toHaveAttribute('datetime', fix.recordedAt);
  }
  expect(queries).toHaveLength(2);
  expect(queries[0].has('cursor')).toBe(false);
  expect(queries[1].get('cursor')).toBeTruthy();
  for (const query of queries) {
    expect(query.get('from')).toBe(defaultBounds.from);
    expect(query.get('to')).toBe(defaultBounds.to);
  }
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
  expect(browserErrors).toEqual([]);
  expect(coordinateSentinels.some(value => consoleText.some(line => line.includes(value)))).toBe(false);
});

test('presets and custom bounds filter stored fixes and distinguish empty states', async ({ page }) => {
  const queries: URLSearchParams[] = [];
  await page.route(reads, route => {
    queries.push(new URL(route.request().url()).searchParams);
    return route.continue();
  });
  await page.goto(mapPath());
  await expect(latestTime(page)).toHaveAttribute('datetime', latest.recordedAt);

  for (const [label, minutes, expectedCount] of [
    ['Last 5 minutes', 5, 1], ['Last 15 minutes', 15, 1], ['Last hour', 60, 2],
    ['Last 4 hours', 240, 3], ['Last 7 days', 10080, 3], ['Last 24 hours', 1440, 3],
  ] as const) {
    const requestCount = queries.length;
    const from = new Date(Date.parse(defaultBounds.to) - minutes * 60_000).toISOString();
    const [response] = await Promise.all([
      page.waitForResponse(response => {
        const url = new URL(response.url());
        return url.pathname === positionsPath(tracker) && url.searchParams.get('from') === from
          && url.searchParams.get('to') === defaultBounds.to;
      }),
      selectRange(page, label),
    ]);
    expect(response.status()).toBe(200);
    expect(queries).toHaveLength(requestCount + 1);
    await expect(latestTime(page)).toHaveAttribute('datetime', latest.recordedAt);
    await expect(page.getByText(`${expectedCount} measurement${expectedCount === 1 ? '' : 's'} · Local time`)).toBeVisible();
    const query = queries.at(-1)!;
    expect(query.get('to')).toBe(defaultBounds.to);
    expect(Date.parse(query.get('to')!) - Date.parse(query.get('from')!)).toBe(minutes * 60_000);
    if (minutes === 5) {
      await expect(map(page).locator('.route-latest')).toHaveCount(1);
      await expect(map(page).locator('.route-start, .recorded-route')).toHaveCount(0);
    }
  }

  await selectRange(page, 'Custom range');
  const count = queries.length;
  await applyCustom(page, '2026-01-15T11:10', '2026-01-23T11:28');
  await expect(status(page)).toContainText('Enter a valid start and end time');
  expect(queries).toHaveLength(count);
  await applyCustom(page, '2026-01-15T11:10', '2026-01-15T11:28');
  await expect(latestTime(page)).toHaveAttribute('datetime', middle.recordedAt);
  await expect(map(page).locator('.route-start, .recorded-route')).toHaveCount(0);
  expect(queries.at(-1)?.get('from')).toBe('2026-01-15T10:10:00.000Z');
  expect(queries.at(-1)?.get('to')).toBe('2026-01-15T10:28:00.000Z');

  await applyCustom(page, '2026-01-15T10:00', '2026-01-15T11:10');
  await expect(latestTime(page)).toHaveAttribute('datetime', first.recordedAt);
  await expect(page.getByText('1 measurement · Local time')).toBeVisible();

  await applyCustom(page, '2026-01-15T05:00', '2026-01-15T06:00');
  await expect(status(page)).toHaveText('No measurements in this time range.');
  await expect(map(page)).toHaveCount(0);

  await page.goto(mapPath('TRK-EMPTY'));
  await expect(status(page)).toHaveText('This tracker has never reported a position.');
  await expect(map(page)).toHaveCount(0);
});

test('a same-route tracker change clears the authorized route for unavailable trackers', async ({ page }) => {
  await page.goto(mapPath());
  await expect(latestTime(page)).toHaveAttribute('datetime', latest.recordedAt);

  for (const id of ['TRK-002', 'UNKNOWN']) {
    // Exercise Angular's reused route with a browser history event.
    await page.evaluate(path => {
      history.pushState(null, '', path);
      dispatchEvent(new PopStateEvent('popstate'));
    }, mapPath(id));
    await expect(page).toHaveURL(mapPath(id));
    await expect(status(page)).toHaveText('This tracker is unavailable.');
    await expect(map(page)).toHaveCount(0);
    await expect(latestTime(page)).toHaveCount(0);
  }
});

test('sign out clears the authenticated route and denies direct reads', async ({ page }) => {
  await page.goto(mapPath());
  await expect(latestTime(page)).toHaveAttribute('datetime', latest.recordedAt);
  await page.getByText('Show route timestamps').click();
  await expect(page.getByRole('list').locator('time')).toHaveCount(3);
  await page.getByRole('button', { name: 'Sign out' }).click();
  await expect(page.getByText('Sign in to view your assigned trackers.')).toBeVisible();
  await expect(map(page)).toHaveCount(0);
  await expect(page.locator('time')).toHaveCount(0);
  await expect(page.getByRole('combobox', { name: 'Tracker' })).toHaveCount(0);
  expect((await page.request.get(positionsPath(tracker), { params: defaultBounds })).status()).toBe(401);
});

test('a delayed real read cannot replace the retried range after an injected failure', async ({ page }) => {
  let release!: () => void;
  let received!: () => void;
  const gate = new Promise<void>(resolve => { release = resolve; });
  const heldResponse = new Promise<void>(resolve => { received = resolve; });
  const calls: string[] = [];
  const cancelled: string[] = [];
  page.on('requestfailed', request => {
    cancelled.push(request.url());
  });
  await page.route(trackerReads, async route => {
    calls.push(route.request().url());
    if (calls.length === 1) {
      const response = await route.fetch();
      expect(response.status()).toBe(200);
      received();
      await gate;
      await route.fulfill({ response });
    } else if (calls.length === 2) {
      await route.fulfill({ status: 503, json: { title: 'Injected failure', status: 503 } });
    } else {
      await route.continue();
    }
  });

  try {
    await page.goto(mapPath());
    await heldResponse;
    await expect(status(page)).toHaveText('Loading route history…');
    await selectRange(page, 'Last 5 minutes');
    await expect.poll(() => cancelled.includes(calls[0])).toBe(true);
    await expect(status(page)).toHaveText('Route history could not be loaded.');
    await expect(map(page)).toHaveCount(0);
    const retry = page.getByRole('button', { name: 'Retry' });
    await expect(retry).toBeVisible();
    // Activate Retry through the keyboard after the range overlay has closed.
    await retry.focus();
    await expect(retry).toBeFocused();
    await retry.press('Enter');
    await expect(latestTime(page)).toHaveAttribute('datetime', latest.recordedAt);
    expect(calls).toHaveLength(3);
    expect(calls[2]).toBe(calls[1]);
  } finally {
    release();
  }
  await expect(page.getByText('1 measurement · Local time')).toBeVisible();
  await expect(map(page).locator('.recorded-route')).toHaveCount(0);
});
