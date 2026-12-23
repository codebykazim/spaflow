const { test, expect } = require('@playwright/test');
const { signIn } = require('./signIn');

test('a spa admin adds a colleague, who must replace the temporary password', async ({ page, browser }) => {
  const email = `new-${Date.now()}@lotus.test`;
  await signIn(page, 'admin@lotus.test');
  await page.getByRole('link', { name: 'Staff' }).click();
  await page.getByRole('button', { name: 'Add person' }).click();
  const dialog = page.getByRole('dialog');
  await dialog.getByRole('textbox', { name: 'First name' }).fill('Nadia');
  await dialog.getByRole('textbox', { name: 'Last name' }).fill('Malik');
  await dialog.getByRole('textbox', { name: 'Email' }).fill(email);
  await dialog.getByRole('button', { name: 'Add', exact: true }).click();
  const temporary = await page.getByRole('dialog').locator('code').innerText();

  const colleague = await (await browser.newContext()).newPage();
  await signIn(colleague, email, temporary);

  await expect(colleague.getByRole('heading', { name: 'Change password' })).toBeVisible();
  await colleague.getByRole('textbox', { name: 'Current password' }).fill(temporary);
  await colleague.getByRole('textbox', { name: 'New password', exact: true }).fill('A-much-better-phrase-9');
  await colleague.getByRole('textbox', { name: 'Repeat new password' }).fill('A-much-better-phrase-9');
  await colleague.getByRole('button', { name: 'Save password' }).click();
  await expect(colleague.getByText('Your password has been changed.')).toBeVisible();
});

test('the session survives a reload and ends on sign out', async ({ page }) => {
  await signIn(page, 'admin@cedar.test');
  await page.getByRole('link', { name: 'Staff' }).click();
  await expect(page.getByRole('row', { name: /admin@cedar.test/ })).toBeVisible();

  await page.reload();
  await expect(page.getByRole('heading', { name: 'Staff' })).toBeVisible();
  // Another spa's staff never appear.
  await expect(page.getByText('admin@lotus.test')).toHaveCount(0);

  await page.getByRole('button', { name: 'Sign out' }).click();
  // Leaving before the sign-in page appears would cancel the sign-out request.
  await expect(page.getByRole('heading', { name: 'Sign in' })).toBeVisible();
  await page.goto('/users');
  await expect(page.getByRole('heading', { name: 'Sign in' })).toBeVisible();
});

test('the Super Admin sees spas but not staff', async ({ page }) => {
  await signIn(page, 'super@spaflow.test');

  await expect(page.getByRole('row', { name: /Lotus Spa/ })).toBeVisible();
  await page.goto('/users');
  await expect(page.getByRole('heading', { name: 'Spas' })).toBeVisible();
});
