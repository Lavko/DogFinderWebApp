import { expect, test } from '@playwright/test';

const account = {
  id: '1080cd13-21a3-4f26-9d26-eef7b0a65bac', email: 'synthetic@example.test',
  emailConfirmed: false, role: 'User', expiresAt: '2026-01-15T12:00:00Z',
};

test('registration, sign-in, provider navigation and logout with mocked HTTP', async ({ page }) => {
  await page.clock.setFixedTime(new Date('2026-01-15T10:00:00Z'));
  let current = false;
  await page.route('**/api/auth/**', async route => {
    const path = new URL(route.request().url()).pathname;
    if (path === '/api/auth/csrf') {
      return route.fulfill({ status: 204, headers: { 'Set-Cookie': 'XSRF-TOKEN=synthetic-token; Path=/' } });
    }
    if (path === '/api/auth/session') {
      return current ? route.fulfill({ json: account }) : route.fulfill({ status: 401, json: { status: 401 } });
    }
    if (path === '/api/auth/register' || path === '/api/auth/login') {
      expect(route.request().headers()['x-xsrf-token']).toBe('synthetic-token');
      if (route.request().postDataJSON().password === 'incorrect passphrase') {
        return route.fulfill({ status: 401, json: { status: 401 } });
      }
      current = true;
      return route.fulfill({ status: path.endsWith('register') ? 201 : 200, json: account });
    }
    if (path === '/api/auth/logout') {
      current = false;
      return route.fulfill({ status: 204 });
    }
    if (path === '/api/auth/google/start') {
      return route.fulfill({ status: 302, headers: { Location: '/sign-in?error=provider_cancelled' } });
    }
    if (path === '/api/auth/apple/start') {
      current = true;
      return route.fulfill({ status: 302, headers: { Location: '/account' } });
    }
    return route.abort();
  });

  await page.goto('/register');
  await page.getByLabel('Email address').fill(account.email);
  await page.getByLabel('Password').fill('synthetic long passphrase');
  await page.getByRole('button', { name: 'Create account' }).click();
  await expect(page.getByText(account.email)).toBeVisible();
  await page.getByRole('button', { name: 'Sign out' }).click();
  await expect(page.getByText('You are not signed in.')).toBeVisible();
  await page.getByRole('link', { name: 'Sign in', exact: true }).click();
  await page.getByLabel('Email address').fill(account.email);
  await page.getByLabel('Password').fill('incorrect passphrase');
  await page.getByRole('button', { name: 'Sign in', exact: true }).click();
  await expect(page.getByRole('alert')).toHaveText('Email or password is incorrect.');
  await page.getByRole('link', { name: 'Sign in with Google' }).click();
  await expect(page.getByRole('alert')).toHaveText('Sign-in was cancelled.');
  await page.getByRole('link', { name: 'Sign in with Apple' }).click();
  await expect(page.getByText(account.email)).toBeVisible();
  await page.reload();
  await expect(page.getByText(account.email)).toBeVisible();
  await expect(page.locator('main')).toBeVisible();
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
});
