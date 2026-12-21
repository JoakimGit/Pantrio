import { expect, test, type Page } from '@playwright/test';
import { readE2EState } from '../e2e-state';

const state = readE2EState();

async function signIn(page: Page, password = state.password): Promise<void> {
  await page.getByLabel('Password').fill(password);
  await page.getByRole('button', { name: 'Sign in' }).click();
}

async function browserSessionStatus(page: Page): Promise<{ status: number; type: string }> {
  return await page.evaluate(async (apiUrl) => {
    const response = await fetch(`${apiUrl}/api/auth/session`, { credentials: 'include' });
    return { status: response.status, type: response.type };
  }, state.apiUrl);
}

test('unauthenticated visit to the protected app redirects to login with the intended path', async ({
  page,
  context,
}) => {
  await page.goto(`${state.spaUrl}/`);

  await expect(page).toHaveURL(/\/login\?/);
  const url = new URL(page.url());
  expect(url.pathname).toBe('/login');
  expect(url.searchParams.get('redirect')).toBe('/');

  await expect(page.getByRole('heading', { name: 'Sign in to Pantrio' })).toBeVisible();
  await expect(page.getByRole('heading', { name: 'Your kitchen at a glance' })).toHaveCount(0);

  expect(await browserSessionStatus(page)).toEqual({ status: 401, type: 'cors' });
  const cookies = await context.cookies();
  expect(cookies.find((cookie) => cookie.name === state.cookieName)).toBeUndefined();
});

test('login form validates blank and incorrect passwords inline', async ({ page, context }) => {
  await page.goto(`${state.spaUrl}/login`);

  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page.getByRole('alert')).toContainText('Password is required.');

  await page.getByLabel('Password').fill('not the password');
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page.getByRole('alert')).toContainText('Incorrect password. Try again.');

  expect(new URL(page.url()).pathname).toBe('/login');
  const cookies = await context.cookies(state.apiUrl);
  expect(cookies.find((cookie) => cookie.name === state.cookieName)).toBeUndefined();
});

test('signing in returns to the intended path, sets the cross-site cookie, and survives reload', async ({
  page,
  context,
}) => {
  await page.goto(`${state.spaUrl}/`);
  await expect(page).toHaveURL(/\/login\?/);

  await signIn(page);

  await expect(page).toHaveURL(`${state.spaUrl}/`);
  await expect(page.getByRole('heading', { name: 'Your kitchen at a glance' })).toBeVisible();
  await expect(page.getByRole('button', { name: 'Sign out' })).toBeVisible();

  const cookies = await context.cookies(state.apiUrl);
  const sessionCookie = cookies.find((cookie) => cookie.name === state.cookieName);
  expect(sessionCookie).toBeDefined();
  expect(sessionCookie?.httpOnly).toBe(true);
  expect(sessionCookie?.secure).toBe(true);
  expect(sessionCookie?.sameSite).toBe('None');

  expect(await browserSessionStatus(page)).toEqual({ status: 204, type: 'cors' });

  await page.reload();
  await expect(page.getByRole('heading', { name: 'Your kitchen at a glance' })).toBeVisible();
});

test('authenticated visits to the login page are redirected into the app', async ({ page }) => {
  await page.goto(`${state.spaUrl}/login`);

  await signIn(page);
  await expect(page.getByRole('heading', { name: 'Your kitchen at a glance' })).toBeVisible();

  await page.goto(`${state.spaUrl}/login`);
  await expect(page).toHaveURL(`${state.spaUrl}/`);
  await expect(page.getByRole('heading', { name: 'Your kitchen at a glance' })).toBeVisible();
});

test('signing out invalidates the session, clears the cookie, and returns to login', async ({
  page,
  context,
  request,
}) => {
  await page.goto(`${state.spaUrl}/login`);
  await signIn(page);
  await expect(page.getByRole('heading', { name: 'Your kitchen at a glance' })).toBeVisible();

  const sessionCookie = (await context.cookies(state.apiUrl)).find((cookie) => cookie.name === state.cookieName);
  expect(sessionCookie).toBeDefined();
  const oldCookieHeader = `${state.cookieName}=${sessionCookie!.value}`;

  await page.getByRole('button', { name: 'Sign out' }).click();
  await expect(page).toHaveURL(/\/login$/);
  await expect(page.getByRole('heading', { name: 'Sign in to Pantrio' })).toBeVisible();

  const remainingCookies = await context.cookies(state.apiUrl);
  expect(remainingCookies.find((cookie) => cookie.name === state.cookieName)).toBeUndefined();
  expect((await browserSessionStatus(page)).status).toBe(401);

  const reuseResponse = await request.get(`${state.apiUrl}/api/auth/session`, {
    headers: { Cookie: oldCookieHeader },
  });
  expect(reuseResponse.status()).toBe(401);

  await page.goto(`${state.spaUrl}/`);
  await expect(page).toHaveURL(/\/login\?/);
  await expect(page.getByRole('heading', { name: 'Sign in to Pantrio' })).toBeVisible();
});

test('route loading spinner shows while the session check is pending', async ({ page }) => {
  await page.goto(`${state.spaUrl}/login`);
  await signIn(page);
  await expect(page.getByRole('heading', { name: 'Your kitchen at a glance' })).toBeVisible();

  await page.route('**/api/auth/session', async (route) => {
    const response = await route.fetch();
    await new Promise((resolve) => setTimeout(resolve, 1200));
    await route.fulfill({ response });
  });

  const navigation = page.reload({ waitUntil: 'domcontentloaded' });
  await expect(page.getByRole('status')).toBeVisible();
  await navigation;
  await expect(page.getByRole('heading', { name: 'Your kitchen at a glance' })).toBeVisible();
});

test('route error screen offers retry and recovers when the API returns', async ({ page }) => {
  await page.goto(`${state.spaUrl}/login`);
  await signIn(page);
  await expect(page.getByRole('heading', { name: 'Your kitchen at a glance' })).toBeVisible();

  let failSession = true;
  await page.route('**/api/auth/session', async (route) => {
    if (failSession) {
      await route.fulfill({
        status: 500,
        contentType: 'application/problem+json',
        body: JSON.stringify({ title: 'Server error', status: 500 }),
      });
    } else {
      await route.continue();
    }
  });

  await page.reload();
  await expect(page.getByRole('heading', { name: 'We could not load Pantrio' })).toBeVisible({ timeout: 20_000 });
  await expect(page.getByRole('button', { name: 'Try again' })).toBeVisible();

  failSession = false;
  await page.getByRole('button', { name: 'Try again' }).click();
  await expect(page.getByRole('heading', { name: 'Your kitchen at a glance' })).toBeVisible();
});

test('mid-session expiry redirects to login and preserves the intended path', async ({
  page,
  context,
  request,
}) => {
  await page.goto(`${state.spaUrl}/login`);
  await signIn(page);
  await expect(page.getByRole('heading', { name: 'Your kitchen at a glance' })).toBeVisible();

  const sessionCookie = (await context.cookies(state.apiUrl)).find((cookie) => cookie.name === state.cookieName);
  expect(sessionCookie).toBeDefined();

  const invalidate = await request.post(`${state.apiUrl}/api/auth/logout`, {
    headers: { Cookie: `${state.cookieName}=${sessionCookie!.value}` },
  });
  expect(invalidate.status()).toBe(204);

  await page.goto(`${state.spaUrl}/`);
  await expect(page).toHaveURL(/\/login\?/);
  expect(new URL(page.url()).searchParams.get('redirect')).toBe('/');
  await expect(page.getByRole('heading', { name: 'Sign in to Pantrio' })).toBeVisible();
});
