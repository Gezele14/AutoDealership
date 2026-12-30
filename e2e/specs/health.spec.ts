import { expect, test } from '@playwright/test';

const apiBaseUrl = process.env.E2E_API_BASE_URL || 'http://localhost:5000';

test.describe('Stage 0 Smoke Tests', () => {
  test('frontend renders foundation shell', async ({ page }) => {
    await page.goto('/');
    await expect(page.getByRole('heading', { name: 'AutoDealership' })).toBeVisible();
  });

  test('backend liveness endpoint responds healthy', async ({ request }) => {
    const response = await request.get(`${apiBaseUrl}/health/live`);
    expect(response.ok()).toBeTruthy();

    const payload = (await response.json()) as { status: string };
    expect(payload.status).toBe('Healthy');
  });
});
