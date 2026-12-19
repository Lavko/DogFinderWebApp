import { expect, test } from '@playwright/test';

test('the root page centers the welcome heading without a backend', async ({ page }) => {
  const errors: string[] = [];
  page.on('pageerror', error => errors.push(error.message));
  page.on('console', message => {
    if (message.type() === 'error') errors.push(message.text());
  });

  await page.goto('/');
  const main = page.getByRole('main');
  const heading = main.getByRole('heading', { level: 1 });
  await expect(heading).toBeVisible();
  await expect(heading).toHaveText('Welcome to DogFinder!');
  await expect(main).toHaveCSS('background-color', 'rgb(255, 255, 255)');
  await expect(heading).toHaveCSS('color', 'rgb(0, 0, 0)');
  await expect(heading).toHaveCSS('text-align', 'center');

  const metrics = await heading.evaluate(element => {
    const rect = element.getBoundingClientRect();
    return {
      fontSize: parseFloat(getComputedStyle(element).fontSize),
      offsetX: Math.abs(rect.left + rect.width / 2 - innerWidth / 2),
      offsetY: Math.abs(rect.top + rect.height / 2 - innerHeight / 2),
      overflow: document.documentElement.scrollWidth > innerWidth,
    };
  });
  expect(metrics.fontSize).toBeGreaterThanOrEqual(32);
  expect(metrics.offsetX).toBeLessThanOrEqual(1);
  expect(metrics.offsetY).toBeLessThanOrEqual(1);
  expect(metrics.overflow).toBe(false);
  expect(errors).toEqual([]);
});

test('Aura styles the map link consistently across system color schemes', async ({ page }) => {
  await page.emulateMedia({ colorScheme: 'light' });
  await page.goto('/');

  const mapLink = page.getByRole('link', { name: 'Open tracker map' });
  await expect(mapLink).toBeVisible();
  await expect(mapLink).not.toHaveCSS('background-color', 'rgba(0, 0, 0, 0)');
  const lightBackground = await mapLink.evaluate(link => getComputedStyle(link).backgroundColor);

  await page.emulateMedia({ colorScheme: 'dark' });
  await page.reload();
  await expect(mapLink).toHaveCSS('background-color', lightBackground);
});
