const AxeBuilder = require('@axe-core/playwright').default;
const { test, expect } = require('@playwright/test');
const { signIn } = require('./signIn');

const PAGES = {
  'admin@lotus.test': [
    '/dashboard', '/users', '/reports', '/schedule', '/guests', '/checkout', '/sales', '/plans', '/therapists',
    '/services', '/rooms', '/password', '/status',
  ],
  'super@spaflow.test': ['/tenants'],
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

    for (const path of paths) {
      // Navigating inside the app keeps the session; a full load would also work but is slower.
      await page.evaluate((to) => {
        window.history.pushState({}, '', to);
        window.dispatchEvent(new PopStateEvent('popstate'));
      }, path);
      await page.waitForLoadState('networkidle');
      await expect(page.getByRole('heading', { level: 1 })).toBeVisible();
      found.push(...(await scan(page, path)));
    }

    expect(found).toEqual([]);
  });
}
