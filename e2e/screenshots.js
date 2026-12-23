// Fills a FRESH installation with demo data, exercises the API and saves the README screenshots.
// Usage (after `docker compose up --wait`):  SPAFLOW_SEED_PASSWORD=... node e2e/screenshots.js
const { chromium } = require('@playwright/test');
const path = require('node:path');

const base = process.env.BASE_URL ?? 'http://localhost:8080';
const password = process.env.SPAFLOW_SEED_PASSWORD;
const out = path.join(__dirname, '..', 'docs', 'screenshots');

async function main() {
  if (!password) throw new Error('Set SPAFLOW_SEED_PASSWORD.');
  const browser = await chromium.launch({ channel: 'chrome' });
  const context = await browser.newContext({ baseURL: base, viewport: { width: 1280, height: 800 } });
  const api = context.request;

  const login = await api.post('/api/auth/login', { data: { email: 'admin@lotus.test', password } });
  if (!login.ok()) throw new Error(`Sign-in failed: ${login.status()}`);
  const headers = { Authorization: `Bearer ${(await login.json()).accessToken}` };

  const call = async (method, url, data, extra = {}) => {
    const response = await api.fetch(url, { method, data, headers: { ...headers, ...extra } });
    if (!response.ok()) throw new Error(`${method} ${url}: ${response.status()} ${response.headers()["www-authenticate"] ?? ""} ${await response.text()}`);
    const text = await response.text();
    return text ? JSON.parse(text) : null;
  };
  const create = async (url, data) => (await call('POST', url, data)).id;

  const category = await create('/api/service-categories', { name: 'Massage' });
  const roomType = await create('/api/room-types', { name: 'Treatment room' });
  const services = [];
  for (const [name, price] of [['Swedish massage', 4500], ['Hot stone therapy', 6000], ['Aromatherapy', 5000]]) {
    services.push(await create('/api/services', { categoryId: category, requiredRoomTypeId: roomType, name, durationMinutes: 60, price }));
  }
  const shifts = [0, 1, 2, 3, 4, 5, 6].map((dayOfWeek) => ({ dayOfWeek, start: '09:00:00', end: '18:00:00' }));
  const therapists = [];
  const rooms = [];
  for (const [first, last, room] of [['Iqra', 'Ahmed', 'Jasmine'], ['Mina', 'Sheikh', 'Cedar']]) {
    const therapist = await create('/api/therapists', { firstName: first, lastName: last, phone: '0300 1234567' });
    await call('PUT', `/api/therapists/${therapist}/services`, { serviceIds: services });
    await call('PUT', `/api/therapists/${therapist}/schedule`, { shifts, breaks: [] });
    const roomId = await create('/api/rooms', { name: room, roomTypeId: roomType, capacity: 1 });
    await call('PUT', `/api/rooms/${roomId}/services`, { serviceIds: services });
    therapists.push(therapist);
    rooms.push(roomId);
  }
  const guests = [];
  for (const [firstName, lastName] of [['Amna', 'Shah'], ['Sana', 'Malik'], ['Hira', 'Khan'], ['Zoya', 'Raza']]) {
    guests.push(await create('/api/guests', { firstName, lastName, phone: '0311 7654321' }));
  }

  // Tomorrow in the demo spa (UTC+5), so every time is still ahead.
  const day = new Date(Date.now() + 29 * 3_600_000).toISOString().slice(0, 10);
  const appointments = [];
  for (const [index, hour] of [10, 11, 13, 15].entries()) {
    appointments.push(await create('/api/appointments', {
      guestId: guests[index], serviceId: services[index % 3], therapistId: therapists[index % 2], roomId: rooms[index % 2],
      startUtc: `${day}T${String(hour - 5).padStart(2, '0')}:00:00Z`,
    }));
  }

  const sell = async (guestId, items, method) => {
    const id = await create('/api/transactions', { guestId, items, discount: 0 });
    const { total } = await call('GET', `/api/transactions/${id}`);
    await call('POST', `/api/transactions/${id}/pay`, { method, amount: total }, { 'Idempotency-Key': `demo-${id}` });
    return id;
  };
  const plan = await create('/api/membership-plans', { name: 'Gold', price: 12000, durationDays: 90, serviceDiscountRate: 0.1 });
  const pack = await create('/api/packages', { name: 'Five massages', serviceId: services[0], sessionCount: 5, price: 20000, validityDays: 180 });
  await sell(guests[0], [{ type: 'Service', id: services[0], quantity: 1, appointmentId: appointments[0] }], 'Cash');
  await sell(guests[1], [{ type: 'Membership', id: plan, quantity: 1 }], 'Card');
  await sell(guests[2], [{ type: 'Package', id: pack, quantity: 1 }], 'Card');
  const refunded = await sell(null, [{ type: 'Service', id: services[1], quantity: 1 }], 'Cash');

  // Writes that nothing above covers, to show the limited database login is enough.
  await call('POST', `/api/transactions/${refunded}/refund`);
  const extra = await create('/api/therapists', { firstName: 'Temp', lastName: 'Person', phone: '1' });
  await call('POST', `/api/therapists/${extra}/time-off`, { startDate: day, endDate: day });
  await call('DELETE', `/api/therapists/${extra}`);
  await call('DELETE', `/api/appointments/${appointments[3]}`);
  await call('POST', '/api/users', { email: `demo-${Date.now()}@lotus.test`, firstName: 'Demo', lastName: 'Person', role: 'Receptionist' });
  const notifications = await call('GET', '/api/notifications');
  await call('POST', '/api/notifications/read', { upToId: notifications.items[0].id });
  for (const url of ['/api/dashboard', '/api/search?q=amna']) await call('GET', url);

  // A separate session: the one used above is already signed in, so /login would redirect.
  const page = await (await browser.newContext({ baseURL: base, viewport: { width: 1280, height: 800 } })).newPage();
  const problems = [];
  // A signed-out visitor's session check answers 401 by design; any other console error fails the run.
  page.on('console', (message) => {
    const expected = message.location().url.endsWith('/api/auth/refresh');
    if (message.type() === 'error' && !expected) problems.push(`${message.text()} ${message.location().url}`);
  });
  await page.goto('/login');
  await page.getByRole('textbox', { name: 'Email' }).fill('admin@lotus.test');
  await page.getByRole('textbox', { name: 'Password' }).fill(password);
  await page.getByRole('button', { name: 'Sign in' }).click();
  await page.getByRole('heading', { name: 'Dashboard' }).waitFor();
  // The refresh cookie has to survive a reload on plain http://localhost.
  await page.reload();
  await page.getByRole('heading', { name: 'Dashboard' }).waitFor();

  const shot = async (name) => {
    await page.waitForLoadState('networkidle');
    await page.screenshot({ path: path.join(out, `${name}.png`) });
  };
  await page.getByText('Revenue this month').waitFor();
  await shot('dashboard');
  await page.getByRole('link', { name: 'Schedule' }).click();
  await page.getByLabel('Schedule date').fill(day);
  await page.getByRole('row', { name: /Amna Shah/ }).waitFor();
  await shot('schedule');
  await page.getByRole('row', { name: /Sana Malik/ }).getByRole('link', { name: 'Bill' }).click();
  await page.getByRole('button', { name: /^Take payment of / }).waitFor();
  await shot('checkout');
  await page.getByRole('link', { name: 'Reports' }).click();
  await page.getByRole('region', { name: 'Revenue', exact: true }).waitFor();
  await shot('reports');

  await browser.close();
  if (problems.length) throw new Error(`Browser errors:\n${problems.join('\n')}`);
  console.log('OK: demo data created, writes succeeded, screenshots saved, no browser errors.');
}

main().catch((error) => {
  console.error(error.message);
  process.exit(1);
});
