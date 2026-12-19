import { expect, test, type Page } from '@playwright/test';
import { tilePng, tileUrl as tiles } from './tile-fixture';

const api = '**/api/trackers/*/positions?*';
const trackerMap = '/trackers/TRK-001/map';
const account = {
  id: '1080cd13-21a3-4f26-9d26-eef7b0a65bac', email: 'tracker-owner@example.test',
  emailConfirmed: false, role: 'User', expiresAt: new Date(Date.now() + 60 * 60_000).toISOString(),
};
const otherAccount = { ...account, id: '2080cd13-21a3-4f26-9d26-eef7b0a65bac', email: 'other-owner@example.test' };
const first = { latitude: 52.22, longitude: 21.01, recordedAt: '2026-01-15T10:00:00.1234566Z' };
const last = { latitude: 52.23, longitude: 21.02, recordedAt: '2026-01-15T10:15:00.1234567Z' };
const history = (positions = [first, last], hasRecordedPositions = true) => ({
  positions, hasRecordedPositions, nextCursor: null,
});

test.use({ timezoneId: 'Europe/Warsaw', locale: 'en-US' });

test.beforeEach(async ({ page }) => {
  await page.route(tiles, route => route.fulfill({ contentType: 'image/png', body: tilePng }));
  await page.route('**/api/auth/session', route => route.fulfill({ json: account }));
  await page.route('**/api/trackers', route => route.fulfill({ json: [{ id: 'TRK-001' }, { id: 'TRK-002' }] }));
});

async function selectRange(page: Page, name: string) {
  await page.getByRole('combobox', { name: 'Time range' }).click();
  await page.getByRole('option', { name, exact: true }).click();
}

test('opens the map by keyboard and shows the fitted route with local times', async ({ page }) => {
  const calls: string[] = [];
  const errors: string[] = [];
  page.on('pageerror', error => errors.push(error.message));
  await page.route(api, route => {
    calls.push(route.request().url());
    expect(route.request().method()).toBe('GET');
    return route.fulfill({ json: history() });
  });
  await page.goto('/');
  expect(calls).toEqual([]);
  const link = page.getByRole('link', { name: 'Open tracker map' });
  await expect(link).toBeVisible();
  await page.keyboard.press('Tab');
  await expect(link).toBeFocused();
  const tile = page.waitForRequest(tiles);
  await page.keyboard.press('Enter');
  await expect(page).toHaveURL(trackerMap);
  const map = page.getByRole('region', { name: 'Recorded route map' });
  await expect(map.locator('.recorded-route')).toHaveAttribute('d', /M.*L/);
  await expect(map.locator('.route-start')).toHaveCount(1);
  await expect(map.locator('.route-latest')).toHaveCount(1);
  const tileHeaders = await (await tile).allHeaders();
  expect(tileHeaders.referer).toBe(new URL(page.url()).origin + '/');
  expect(tileHeaders['cache-control']).toBeUndefined();
  await expect(page.getByRole('link', { name: '© OpenStreetMap contributors' }))
    .toHaveAttribute('href', 'https://www.openstreetmap.org/copyright');
  await expect(page.getByText('11:15:00.1234567 AM', { exact: false })).toBeVisible();

  const summary = page.getByText('Show route timestamps');
  await summary.focus();
  await page.keyboard.press('Enter');
  const times = page.getByRole('list').locator('time');
  await expect(times).toHaveCount(2);
  await expect(times.nth(0)).toHaveAttribute('datetime', first.recordedAt);
  await expect(times.nth(1)).toHaveAttribute('datetime', last.recordedAt);
  await expect(times.nth(1)).toContainText('11:15:00.1234567 AM');

  const bounds = await map.boundingBox();
  expect(bounds?.width).toBeGreaterThan(250);
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
  const query = new URL(calls[0]).searchParams;
  expect(Date.parse(query.get('to')!) - Date.parse(query.get('from')!)).toBe(86_400_000);
  expect(errors).toEqual([]);
});

test('filters by preset and validated local dates and shows a lone marker when tiles fail', async ({ page }) => {
  const calls: string[] = [];
  await page.unroute(tiles);
  await page.route(tiles, route => route.fulfill({ status: 503 }));
  await page.route(api, route => {
    calls.push(route.request().url());
    return route.fulfill({ json: history([last]) });
  });
  await page.goto(trackerMap);
  await expect(page.getByText('Map tiles are unavailable.', { exact: false })).toBeVisible();
  await expect(page.locator('.route-latest')).toHaveCount(1);
  await expect(page.locator('.route-start, .recorded-route')).toHaveCount(0);
  await expect(page.getByText('11:15:00.1234567 AM', { exact: false })).toBeVisible();

  const combo = page.getByRole('combobox', { name: 'Time range' });
  await combo.focus();
  await page.keyboard.press('ArrowDown');
  await page.keyboard.press('Home');
  await page.keyboard.press('Enter');
  await expect.poll(() => calls.length).toBe(2);
  let query = new URL(calls[1]).searchParams;
  expect(Date.parse(query.get('to')!) - Date.parse(query.get('from')!)).toBe(300_000);
  await combo.press('ArrowDown');
  await combo.press('End');
  await combo.press('Enter');

  const from = page.getByLabel('From (local time)');
  const to = page.getByLabel('To (local time)');
  const apply = page.getByRole('button', { name: 'Apply range' });
  await from.fill('2026-01-15T11:00');
  await to.fill('2026-01-23T12:00');
  await apply.click();
  await expect(page.getByText('Enter a valid start and end time', { exact: false })).toBeVisible();
  expect(calls).toHaveLength(2);
  await to.fill('2026-01-15T12:00');
  await apply.click();
  await expect.poll(() => calls.length).toBe(3);
  query = new URL(calls[2]).searchParams;
  expect(query.get('from')).toBe('2026-01-15T10:00:00.000Z');
  expect(query.get('to')).toBe('2026-01-15T11:00:00.000Z');
  await expect(page.locator('.route-latest')).toHaveCount(1);
});

test('clears the route for empty and inaccessible results', async ({ page }) => {
  let response: { status: number; json: unknown } = { status: 200, json: history() };
  await page.route(api, route => route.fulfill(response));
  await page.goto(trackerMap);
  await expect(page.locator('.recorded-route')).toBeVisible();

  const cases = [
    { filter: 'Last hour', status: 200, json: history([]), message: 'No measurements in this time range.' },
    { filter: 'Last 4 hours', status: 200, json: history([], false), message: 'This tracker has never reported a position.' },
    { filter: 'Last 15 minutes', status: 403, json: { status: 403 }, message: 'You do not have access to this tracker.' },
    { filter: 'Last 7 days', status: 404, json: { status: 404 }, message: 'This tracker is unavailable.' },
  ];
  for (const { filter, status, json, message } of cases) {
    response = { status, json };
    await selectRange(page, filter);
    await expect(page.getByRole('region', { name: 'Route status' }).getByRole('status')).toHaveText(message);
    await expect(page.getByRole('region', { name: 'Recorded route map' })).toHaveCount(0);
    await expect(page.getByText('Latest fix in this range')).toHaveCount(0);
  }
});

test('ignores a delayed response and retries the current range', async ({ page }) => {
  let releaseFirst!: () => void;
  const firstResponse = new Promise<void>(resolve => { releaseFirst = resolve; });
  const calls: string[] = [];
  await page.route(api, async route => {
    calls.push(route.request().url());
    if (calls.length === 1) {
      await firstResponse;
      await route.fulfill({ json: history([first]) });
    } else if (calls.length === 2) {
      await route.fulfill({ status: 500, json: { status: 500 } });
    } else {
      await route.fulfill({ json: history([last]) });
    }
  });

  try {
    await page.goto(trackerMap);
    await expect.poll(() => calls.length).toBe(1);
    await expect(page.getByRole('region', { name: 'Route status' }).getByRole('status')).toHaveText('Loading route history…');
    await selectRange(page, 'Last hour');
    await expect(page.getByRole('region', { name: 'Route status' }).getByRole('status')).toHaveText('Route history could not be loaded.');
    await page.getByRole('button', { name: 'Retry' }).click();
    await expect(page.locator('time.latest')).toHaveAttribute('datetime', last.recordedAt);
    expect(calls[2]).toBe(calls[1]);
  } finally {
    releaseFirst();
  }
  await expect(page.locator('time.latest')).toHaveAttribute('datetime', last.recordedAt);
});

test('shows a shared start and end marker when a route returns to its starting point', async ({ page }) => {
  const end = { ...first, recordedAt: '2026-01-15T10:30:00Z' };
  await page.route(api, route => route.fulfill({ json: history([first, last, end]) }));
  await page.goto(trackerMap);

  const map = page.getByRole('region', { name: 'Recorded route map' });
  await expect(map.locator('.recorded-route')).toHaveAttribute('d', /M.*L.*L/);
  await expect(map.getByText('Start and end · latest fix')).toBeVisible();
  await expect(map.locator('.route-latest')).toHaveCount(1);
  await expect(map.locator('.route-start')).toHaveCount(0);
});

test('shows full fractional seconds in local time for measurements in the same second', async ({ page }) => {
  const next = { ...last, recordedAt: '2026-01-15T10:00:00.1234567Z' };
  const wholeSecond = { ...first, recordedAt: '2026-01-15T09:59:59Z' };
  await page.route(api, route => route.fulfill({ json: history([wholeSecond, first, next]) }));
  await page.goto(trackerMap);

  await expect(page.locator('time.latest')).toContainText('11:00:00.1234567');
  await page.getByText('Show route timestamps').click();
  const times = page.getByRole('list').locator('time');
  await expect(times).toHaveCount(3);
  await expect(times.nth(0)).toContainText('10:59:59 AM');
  await expect(times.nth(1)).toContainText('11:00:00.1234566');
  await expect(times.nth(2)).toContainText('11:00:00.1234567');
  await expect(times.nth(2)).toHaveAttribute('datetime', next.recordedAt);
});

test('shows no assignments or session without fetching any history', async ({ page }) => {
  let reads = 0;
  let listings = 0;
  await page.route(api, route => {
    reads++;
    return route.fulfill({ json: history() });
  });
  await page.route('**/api/trackers', route => {
    listings++;
    return route.fulfill({ json: [] });
  });
  await page.goto('/trackers');
  await expect(page.getByText('No trackers are assigned to your account.')).toBeVisible();
  expect(reads).toBe(0);
  expect(listings).toBe(1);

  await page.route('**/api/auth/session', route => route.fulfill({ status: 401, json: { status: 401 } }));
  await page.goto(trackerMap);
  await expect(page.getByText('Sign in to view your assigned trackers.')).toBeVisible();
  await expect(page.getByRole('combobox', { name: 'Tracker' })).toHaveCount(0);
  expect(reads).toBe(0);
  expect(listings).toBe(1);
});

test('account changes and logout cancel partial pages and clear route data', async ({ page }) => {
  let current = account;
  let release!: () => void;
  let pending!: () => void;
  const gate = new Promise<void>(resolve => { release = resolve; });
  const held = new Promise<void>(resolve => { pending = resolve; });
  await page.route('**/api/auth/session', route => route.fulfill({ json: current }));
  await page.route('**/api/trackers', route => route.fulfill({
    json: [{ id: current.id === account.id ? 'TRK-001' : 'TRK-002' }],
  }));
  await page.route('**/api/auth/csrf', route => route.fulfill({
    status: 204, headers: { 'Set-Cookie': 'XSRF-TOKEN=synthetic-token; Path=/' },
  }));
  await page.route('**/api/auth/logout', route => route.fulfill({ status: 204 }));
  await page.route(api, async route => {
    const url = new URL(route.request().url());
    if (url.pathname.includes('TRK-002')) return route.fulfill({ json: history([last]) });
    if (url.searchParams.has('cursor')) {
      pending();
      await gate;
      return route.fulfill({ json: history([first]) });
    }
    return route.fulfill({ json: { ...history([first]), nextCursor: 'next' } });
  });

  try {
    await page.goto(trackerMap);
    await held;
    await expect(page.getByText('Loading route history…')).toBeVisible();
    current = otherAccount;
    await page.getByRole('button', { name: 'Refresh trackers' }).click();
    await expect(page.getByText('This tracker is unavailable.')).toBeVisible();
    await expect(page.locator('time')).toHaveCount(0);
    const picker = page.getByRole('combobox', { name: 'Tracker' });
    await picker.click();
    await expect(page.getByRole('option', { name: 'TRK-001' })).toHaveCount(0);
    await page.getByRole('option', { name: 'TRK-002' }).click();
    await expect(page.locator('time.latest')).toHaveAttribute('datetime', last.recordedAt);
  } finally {
    release();
  }
  await expect(page.locator('time.latest')).toHaveAttribute('datetime', last.recordedAt);
  await page.getByRole('button', { name: 'Sign out' }).click();
  await expect(page.getByText('Sign in to view your assigned trackers.')).toBeVisible();
  await expect(page.locator('time')).toHaveCount(0);
  await expect(page.getByRole('region', { name: 'Recorded route map' })).toHaveCount(0);
});

test('revoked continuation clears the picker and a later refresh allows regrant', async ({ page }) => {
  let revoked = false;
  await page.route('**/api/trackers', route => route.fulfill({ json: revoked ? [] : [{ id: 'TRK-001' }] }));
  let attempts = 0;
  await page.route(api, route => {
    if (attempts++ === 0) return route.fulfill({ json: history() });
    if (attempts === 2) return route.fulfill({ json: { ...history([first]), nextCursor: 'next' } });
    if (attempts === 3) {
      revoked = true;
      return route.fulfill({ status: 404, json: { status: 404 } });
    }
    return route.fulfill({ json: history() });
  });
  await page.goto(trackerMap);
  await expect(page.locator('time.latest')).toHaveAttribute('datetime', last.recordedAt);
  await page.getByRole('button', { name: 'Refresh route' }).click();
  await expect(page.getByText('This tracker is unavailable.')).toBeVisible();
  await expect(page.locator('time')).toHaveCount(0);
  await expect(page.getByRole('combobox', { name: 'Tracker' })).toHaveCount(0);
  revoked = false;
  await page.getByRole('button', { name: 'Refresh trackers' }).click();
  await expect(page.locator('time.latest')).toHaveAttribute('datetime', last.recordedAt);
});

test('an expired session on a continuation clears private state', async ({ page }) => {
  await page.route(api, route => {
    const url = new URL(route.request().url());
    return url.searchParams.has('cursor')
      ? route.fulfill({ status: 401, json: { status: 401 } })
      : route.fulfill({ json: { ...history([first]), nextCursor: 'next' } });
  });
  await page.goto(trackerMap);
  await expect(page.getByText('Sign in to view your assigned trackers.')).toBeVisible();
  await expect(page.locator('time')).toHaveCount(0);
  await expect(page.getByRole('combobox', { name: 'Tracker' })).toHaveCount(0);
});
