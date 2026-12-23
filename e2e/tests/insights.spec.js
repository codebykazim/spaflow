const { test, expect } = require('@playwright/test');
const { signIn } = require('./signIn');

test('an admin sees the dashboard, reports, search and notifications', async ({ page }, testInfo) => {
  await signIn(page, 'admin@lotus.test');
  await expect(page.getByRole('heading', { name: 'Dashboard' })).toBeVisible();
  await expect(page.getByText('Revenue this month')).toBeVisible();
  await page.screenshot({ path: testInfo.outputPath('dashboard.png'), fullPage: true });

  await page.getByRole('link', { name: 'Reports' }).click();
  await expect(page.getByRole('region', { name: 'Revenue', exact: true })).toBeVisible();
  await expect(page.getByRole('region', { name: 'Popular services' })).toBeVisible();
  await page.screenshot({ path: testInfo.outputPath('reports.png'), fullPage: true });

  await page.getByRole('textbox', { name: 'Search everything' }).fill('admin-has-no-such-record');
  await expect(page.getByText('No matches.')).toBeVisible();

  await page.getByRole('button', { name: /^Notifications, / }).click();
  await expect(page.getByRole('menu')).toBeVisible();
});
