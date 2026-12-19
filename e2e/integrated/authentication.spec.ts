import { readFile } from 'node:fs/promises';
import { expect, test } from '@playwright/test';

test('email registration and application session work through the actual API and proxy', async ({ page }, testInfo) => {
  const email = `synthetic-${testInfo.project.name}-${testInfo.repeatEachIndex}@example.test`;
  const password = 'synthetic long passphrase';
  await page.goto('/register');
  await page.getByLabel('Email address').fill(email);
  await page.getByLabel('Password').fill(password);
  await page.getByRole('button', { name: 'Create account' }).click();
  await expect(page.getByText(email)).toBeVisible();
  await expect(page.getByText('Your email address is unconfirmed.')).toBeVisible();
  await page.getByRole('link', { name: 'Open tracker map' }).click();
  await expect(page.getByText('No trackers are assigned to your account.')).toBeVisible();
  await expect(page.getByRole('combobox', { name: 'Tracker' })).toHaveCount(0);
  await page.getByRole('link', { name: 'Account', exact: true }).click();

  await page.reload();
  await expect(page.getByText(email)).toBeVisible();
  const cookie = (await page.context().cookies()).find(item => item.name === 'DogFinder.Session');
  expect(cookie?.httpOnly).toBe(true);
  await page.getByRole('button', { name: 'Sign out' }).click();
  await expect(page.getByText('You are not signed in.')).toBeVisible();
  await page.reload();
  await expect(page.getByText('You are not signed in.')).toBeVisible();

  await page.getByRole('link', { name: 'Sign in', exact: true }).click();
  await page.getByLabel('Email address').fill(email);
  await page.getByLabel('Password').fill(password);
  await page.getByRole('button', { name: 'Sign in', exact: true }).click();
  await expect(page.getByText(email)).toBeVisible();
  for (const logPath of [process.env.DOGFINDER_E2E_API_LOG!, process.env.DOGFINDER_E2E_ANGULAR_LOG!]) {
    const log = await readFile(logPath, 'utf8');
    expect(log.includes(password), 'password leaked to log').toBe(false);
    expect(log.includes(cookie!.value), 'session cookie leaked to log').toBe(false);
  }
});
