const { test, expect } = require('@playwright/test');
const { signIn } = require('./signIn');

test('the status page shows the database as healthy through the real API', async ({ page }) => {
  await signIn(page, 'therapist@lotus.test');
  await page.getByRole('link', { name: 'System status' }).click();

  await expect(page.getByRole('heading', { name: 'System status' })).toBeVisible();
  await expect(page.getByRole('row', { name: /database healthy/i })).toBeVisible();
});
