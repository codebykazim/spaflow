const { test, expect } = require('@playwright/test');
const { signIn } = require('./signIn');

// The E2E database keeps its rows between runs, so names are unique per run.
const run = Date.now().toString(36);

const openForm = async (page, button) => {
  await page.getByRole('button', { name: button }).click();
  return page.getByRole('dialog');
};

async function addName(page, button, name) {
  await page.getByRole('button', { name: button }).click();
  const dialog = page.getByRole('dialog', { name: button });
  await dialog.getByRole('textbox', { name: 'New name' }).fill(name);
  await dialog.getByRole('button', { name: 'Add' }).click();
  await expect(dialog.getByText(name)).toBeVisible();
  await page.keyboard.press('Escape');
  await expect(dialog).toBeHidden();
}

test('an admin sets up a service and a therapist with working hours', async ({ page }) => {
  await signIn(page, 'admin@lotus.test');

  await page.getByRole('link', { name: 'Services' }).click();
  await addName(page, 'Categories', `Massage ${run}`);
  await addName(page, 'Room types', `Treatment ${run}`);
  let dialog = await openForm(page, 'Add service');
  await dialog.getByRole('textbox', { name: 'Name' }).fill(`Hot stone ${run}`);
  await dialog.getByRole('combobox', { name: 'Category' }).selectOption({ label: `Massage ${run}` });
  await dialog.getByRole('combobox', { name: 'Room type needed' }).selectOption({ label: `Treatment ${run}` });
  await dialog.getByRole('spinbutton', { name: 'Price' }).fill('4500');
  await dialog.getByRole('button', { name: 'Save' }).click();
  await page.getByRole('textbox', { name: 'Search services' }).fill(run);
  await expect(page.getByRole('row', { name: new RegExp(`Hot stone ${run}.*4500\\.00`) })).toBeVisible();

  await page.getByRole('link', { name: 'Therapists' }).click();
  dialog = await openForm(page, 'Add therapist');
  await dialog.getByRole('textbox', { name: 'First name' }).fill('Mina');
  await dialog.getByRole('textbox', { name: 'Last name' }).fill(run);
  await dialog.getByRole('textbox', { name: 'Phone' }).fill('0300 0000000');
  await dialog.getByRole('button', { name: 'Save' }).click();
  await page.getByRole('textbox', { name: 'Search therapists' }).fill(run);
  await page.getByRole('row', { name: new RegExp(run) }).getByRole('link', { name: 'Schedule' }).click();

  await page.getByRole('button', { name: 'Add shift' }).click();
  await page.getByRole('button', { name: 'Save hours' }).click();
  await expect(page.getByText('Saved.')).toBeVisible();
  await page.reload();
  await expect(page.getByRole('textbox', { name: 'Shift start' }).or(page.getByLabel('Shift start'))).toHaveValue('09:00');
});

test('a receptionist registers and finds a guest', async ({ page }) => {
  await signIn(page, 'reception@lotus.test');
  await page.getByRole('link', { name: 'Guests' }).click();

  const dialog = await openForm(page, 'Add guest');
  await dialog.getByRole('textbox', { name: 'First name' }).fill('Areeba');
  await dialog.getByRole('textbox', { name: 'Last name' }).fill(run);
  await dialog.getByRole('textbox', { name: 'Phone' }).fill('0311 1111111');
  await dialog.getByRole('button', { name: 'Save' }).click();
  await page.getByRole('textbox', { name: 'Search guests' }).fill(run);

  await expect(page.getByRole('row', { name: new RegExp(`Areeba ${run}`) })).toBeVisible();
});
