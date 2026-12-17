import { readFile } from 'node:fs/promises';
import { expect, request } from '@playwright/test';
import { conflict, coordinateSentinels, defaultBounds, first, latest, middle, positions, positionsPath, tracker } from './fixtures';

export default async function setup() {
  const api = await request.newContext({ baseURL: process.env.DOGFINDER_E2E_API });

  try {
    // POST as the configured device. Deliver an older fix after the latest fix.
    for (const fix of [latest, first, middle]) {
      const response = await api.post(positionsPath(tracker), { data: fix });
      expect(response.status(), 'new device fix').toBe(201);
      expect(await response.text()).toBe('');
    }
    const retry = await api.post(positionsPath(tracker), { data: { ...latest, speed: null } });
    expect(retry.status()).toBe(200);
    expect(await retry.text()).toBe('');

    const different = await api.post(positionsPath(tracker), { data: conflict });
    expect(different.status()).toBe(409);
    expect(different.headers()['content-type']).toContain('application/problem+json');
    expect(await different.json()).toMatchObject({ status: 409 });

    const forbiddenWrite = await api.post(positionsPath('TRK-002'), { data: latest });
    expect(forbiddenWrite.status()).toBe(404);

    const stored = await api.get(positionsPath(tracker), { params: defaultBounds });
    expect(stored.status()).toBe(200);
    expect(await stored.json()).toEqual({ positions, hasRecordedPositions: true, nextCursor: null });

    const denied = await api.get(positionsPath('TRK-002'), { params: defaultBounds });
    const unknown = await api.get(positionsPath('UNKNOWN'), { params: defaultBounds });
    for (const response of [denied, unknown]) {
      expect(response.status()).toBe(404);
      expect(response.headers()['content-type']).toContain('application/problem+json');
    }
    const deniedText = await denied.text();
    for (const sentinel of coordinateSentinels) {
      expect(deniedText.includes(sentinel), '404 response contains a synthetic coordinate').toBe(false);
    }
    expect(JSON.parse(deniedText)).toEqual(await unknown.json());
  } finally {
    await api.dispose();
  }

  return async () => {
    const apiLog = await readFile(process.env.DOGFINDER_E2E_API_LOG!, 'utf8');
    const angularLog = await readFile(process.env.DOGFINDER_E2E_ANGULAR_LOG!, 'utf8');
    expect(apiLog).toContain('DogFinder database connection verified.');
    for (const log of [apiLog, angularLog]) {
      for (const sentinel of coordinateSentinels) {
        expect(log.includes(sentinel), 'server log contains a synthetic coordinate').toBe(false);
      }
    }
  };
}
