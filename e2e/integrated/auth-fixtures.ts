import { expect, type APIRequestContext } from '@playwright/test';

export const firstEmail = 'tracker-owner-1@example.test';
export const secondEmail = 'tracker-owner-2@example.test';
export const fixturePassword = 'synthetic long passphrase';

export async function signIn(api: APIRequestContext, email = firstEmail) {
  expect((await api.get('/api/auth/csrf')).status()).toBe(204);
  const token = (await api.storageState()).cookies.find(cookie => cookie.name === 'XSRF-TOKEN');
  expect(token).toBeTruthy();
  const response = await api.post('/api/auth/login', {
    headers: { 'X-XSRF-TOKEN': token!.value },
    data: { email, password: fixturePassword },
  });
  expect(response.status()).toBe(200);
  expect((await response.json()).email).toBe(email);
}
