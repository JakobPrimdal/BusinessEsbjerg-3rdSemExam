import { test, expect } from '@playwright/test';

test('Frontend is running and UI load', async ({ page, request }) => {
    const apiResponse = await request.get('http://localhost:3000');
    expect(apiResponse.status()).toBe(200);

    await page.goto('/');
    await expect(page.locator('#root')).toBeVisible();
});

test('Backend is running', async ({ page, request }) => {
    const apiResponse = await request.get('http://localhost:5194/swagger');
    expect(apiResponse.status()).toBe(200);
});