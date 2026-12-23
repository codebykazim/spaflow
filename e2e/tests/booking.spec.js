const { test, expect } = require('@playwright/test');
const { signIn } = require('./signIn');

const run = `${Date.now().toString(36)}b`;

/** Prepares a bookable service through the API, as the spa admin would. */
async function prepare(request) {
  const login = await request.post('/api/auth/login', {
    data: { email: 'admin@lotus.test', password: process.env.SPAFLOW_SEED_PASSWORD },
  });
  const headers = { Authorization: `Bearer ${(await login.json()).accessToken}` };
  const create = async (path, data) => (await (await request.post(path, { headers, data })).json()).id;
  const put = async (path, data) => expect((await request.put(path, { headers, data })).ok()).toBeTruthy();

  const categoryId = await create('/api/service-categories', { name: `Facial ${run}` });
  const roomTypeId = await create('/api/room-types', { name: `Quiet ${run}` });
  const serviceId = await create('/api/services', {
    categoryId, requiredRoomTypeId: roomTypeId, name: `Glow ${run}`, durationMinutes: 60, price: 3000,
  });
  const roomId = await create('/api/rooms', { name: `Pearl ${run}`, roomTypeId, capacity: 1 });
  const therapistId = await create('/api/therapists', { firstName: 'Iqra', lastName: run, phone: '1' });
  await put(`/api/rooms/${roomId}/services`, { serviceIds: [serviceId] });
  await put(`/api/therapists/${therapistId}/services`, { serviceIds: [serviceId] });
  const shifts = [0, 1, 2, 3, 4, 5, 6].map((dayOfWeek) => ({ dayOfWeek, start: '09:00:00', end: '17:00:00' }));
  await put(`/api/therapists/${therapistId}/schedule`, { shifts, breaks: [] });
  await create('/api/guests', { firstName: 'Sana', lastName: run, phone: '0300' });
}

test('a receptionist books a free time, which is then taken, and confirms and takes payment', async ({ page, request }) => {
  await prepare(request);
  await signIn(page, 'reception@lotus.test');
  const date = new Date(Date.now() + 7 * 86_400_000).toISOString().slice(0, 10);
  await page.getByRole('link', { name: 'Schedule' }).click();
  await expect(page.getByRole('heading', { name: 'Schedule' })).toBeVisible();
  await page.getByRole('textbox', { name: 'Schedule date' }).or(page.getByLabel('Schedule date')).fill(date);

  const openBooking = async () => {
    await page.getByRole('button', { name: 'Book appointment' }).click();
    const dialog = page.getByRole('dialog', { name: 'Book appointment' });
    await expect(dialog.getByLabel('Date')).toHaveValue(date);
    await dialog.getByRole('textbox', { name: 'Find guest' }).fill(run);
    const guest = dialog.getByRole('combobox', { name: 'Guest' });
    await expect(guest.locator('option')).toHaveCount(2);
    await guest.selectOption({ index: 1 });
    await dialog.getByRole('combobox', { name: 'Service' }).selectOption({ label: `Glow ${run}` });
    return dialog;
  };

  let dialog = await openBooking();
  await dialog.getByRole('button', { name: `10:00 · Iqra ${run}` }).click();
  await dialog.getByRole('button', { name: 'Confirm booking' }).click();
  const row = page.getByRole('row', { name: new RegExp(`10:00.*Sana ${run}`) });
  await expect(row).toContainText('Pending');

  dialog = await openBooking();
  await expect(dialog.getByRole('button', { name: `11:00 · Iqra ${run}` })).toBeVisible();
  await expect(dialog.getByRole('button', { name: `10:30 · Iqra ${run}` })).toHaveCount(0);
  await page.keyboard.press('Escape');
  await expect(dialog).toBeHidden();

  await row.getByRole('button', { name: 'Confirm' }).click();
  await expect(row).toContainText('Confirmed');
  await expect(row.getByRole('button', { name: 'Check in' })).toHaveCount(0);

  await row.getByRole('link', { name: 'Bill' }).click();
  await page.getByRole('button', { name: /^Take payment of / }).click();
  const receipt = page.getByRole('dialog', { name: 'Receipt' });
  await expect(receipt).toContainText('Paid');
  await expect(receipt).toContainText(`Glow ${run}`);
  await page.keyboard.press('Escape');
  await page.getByRole('link', { name: 'Schedule' }).click();
  await page.getByLabel('Schedule date').fill(date);
  await expect(row).toContainText('Paid');
  await expect(row.getByRole('button', { name: 'Cancel' })).toHaveCount(0);

  await page.getByRole('link', { name: 'Sales' }).click();
  await expect(page.getByRole('row', { name: new RegExp(`Sana ${run}.*Paid`) })).toBeVisible();
});
