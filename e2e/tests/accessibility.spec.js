const AxeBuilder = require('@axe-core/playwright').default;
const { test, expect } = require('@playwright/test');
const { signIn } = require('./signIn');

// Each path with its own heading, so a scan never runs on the page that was there before.
const PAGES = {
  'admin@lotus.test': {
    '/dashboard': 'Dashboard', '/users': 'Staff', '/reports': 'Reports', '/schedule': 'Schedule', '/guests': 'Guests',
    '/checkout': 'Checkout', '/sales': 'Sales', '/plans': 'Memberships and packages', '/therapists': 'Therapists',
    '/services': 'Services', '/rooms': 'Rooms', '/password': 'Change password', '/status': 'System status',
  },
  'super@spaflow.test': { '/tenants': 'Spas' },
};

const scan = async (page, where) => {
  const { violations } = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa']).analyze();
  if (process.env.AXE_DETAIL) for (const v of violations) for (const n of v.nodes) console.log("AXE", v.id, (n.any[0]?.message ?? n.failureSummary).replace(/\s+/g, " ").slice(0, 170), "|", n.html.slice(0, 90));
  return violations.map((v) => `${where}: ${v.id} (${v.impact}) ${v.nodes.length}x, e.g. ${v.nodes[0].target.join(' ')}`);
};

test('the sign-in page has no detectable accessibility violations', async ({ page }) => {
  await page.goto('/login');
  await expect(page.getByRole('heading', { name: 'Sign in' })).toBeVisible();

  expect(await scan(page, '/login')).toEqual([]);
});

for (const [account, paths] of Object.entries(PAGES)) {
  test(`pages of ${account} have no detectable accessibility violations`, async ({ page }) => {
    // One test scans many pages.
    test.slow();
    await signIn(page, account);
    await expect(page.getByRole('button', { name: 'Sign out' })).toBeVisible();
    const found = [];

    for (const [path, heading] of Object.entries(paths)) {
      // Navigating inside the app keeps the session; a full load would also work but is slower.
      await page.evaluate((to) => {
        window.history.pushState({}, '', to);
        window.dispatchEvent(new PopStateEvent('popstate'));
      }, path);
      await page.waitForLoadState('networkidle');
      await expect(page.getByRole('heading', { level: 1, name: heading, exact: true }), path).toBeVisible();
      // A pointer left over a chart opens a tooltip, which would be scanned half faded in.
      await page.mouse.move(0, 0);
      await expect(page.getByRole('tooltip')).toHaveCount(0);
      found.push(...(await scan(page, path)));
    }

    expect(found).toEqual([]);
  });
}
