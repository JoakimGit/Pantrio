import { expect, test, type Page } from '@playwright/test';
import { readE2EState } from '../e2e-state';

const state = readE2EState();

async function signIn(page: Page) {
  await page.goto(`${state.spaUrl}/login`);
  await page.getByLabel('Password').fill(state.password);
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page).toHaveURL(`${state.spaUrl}/`);
}

async function openTags(page: Page) {
  await signIn(page);
  await page.getByRole('link', { name: 'Tags' }).click();
  await expect(page).toHaveURL(`${state.spaUrl}/tags`);
  await expect(page.getByRole('heading', { name: 'Tags' })).toBeVisible();
}

async function apiTagNames(page: Page) {
  return await page.evaluate(async (apiUrl) => {
    const response = await fetch(`${apiUrl}/api/tags`, { credentials: 'include' });
    const payload: unknown = await response.json();
    if (!Array.isArray(payload)) {
      throw new Error('Expected the tags response to be an array.');
    }
    return payload.map((tag) => {
      if (typeof tag !== 'object' || tag === null || !('name' in tag) || typeof tag.name !== 'string') {
        throw new Error('Expected each tag to have a string name.');
      }
      return tag.name;
    });
  }, state.apiUrl);
}

async function deleteTagThroughUi(page: Page, name: string) {
  const row = page.getByRole('list', { name: 'Tags' }).getByRole('listitem').filter({ hasText: name });
  await row.getByRole('button', { name: `Delete ${name}` }).click();
  await row.getByRole('button', { name: 'Confirm delete' }).click();
  await expect(row).toHaveCount(0);
}

test('owner can create, rename, and delete tags with confirmation through the real API', async ({
  page,
}) => {
  await openTags(page);

  await page.getByRole('button', { name: 'New tag' }).click();
  let dialog = page.getByRole('dialog', { name: 'Add a tag' });
  await dialog.getByLabel('New tag name').fill('Dinner');
  await dialog.getByRole('button', { name: 'Add tag' }).click();
  await expect(dialog).toHaveCount(0);

  const tagList = page.getByRole('list', { name: 'Tags' });
  const dinnerRow = tagList.getByRole('listitem').filter({ hasText: 'Dinner' });
  await expect(dinnerRow).toBeVisible();
  await expect.poll(async () => await apiTagNames(page)).toContain('Dinner');

  await dinnerRow.getByRole('button', { name: 'Rename Dinner' }).click();
  dialog = page.getByRole('dialog', { name: 'Rename Dinner' });
  await dialog.getByRole('textbox', { name: 'Name' }).fill('Supper');
  await dialog.getByRole('button', { name: 'Save' }).click();
  await expect(dialog).toHaveCount(0);

  const supperRow = tagList.getByRole('listitem').filter({ hasText: 'Supper' });
  await expect(supperRow).toBeVisible();
  await expect(dinnerRow).toHaveCount(0);
  await expect.poll(async () => await apiTagNames(page)).toContain('Supper');
  expect(await apiTagNames(page)).not.toContain('Dinner');

  await supperRow.getByRole('button', { name: 'Delete Supper' }).click();
  await expect(supperRow).toContainText('Delete tag "Supper"?');
  await supperRow.getByRole('button', { name: 'Cancel' }).click();
  await expect(supperRow).toContainText('Supper');
  await expect(supperRow.getByRole('button', { name: 'Confirm delete' })).toHaveCount(0);

  await deleteTagThroughUi(page, 'Supper');
  await expect.poll(async () => await apiTagNames(page)).not.toContain('Supper');
});

test('tag create and rename collisions show inline feedback naming the existing tag', async ({
  page,
}) => {
  await openTags(page);

  const tagList = page.getByRole('list', { name: 'Tags' });

  await page.getByRole('button', { name: 'New tag' }).click();
  let dialog = page.getByRole('dialog', { name: 'Add a tag' });
  await dialog.getByLabel('New tag name').fill('   ');
  await dialog.getByRole('button', { name: 'Add tag' }).click();
  await expect(dialog.getByRole('alert')).toHaveText('Name is required.');

  await dialog.getByLabel('New tag name').fill('Dinner');
  await dialog.getByRole('button', { name: 'Add tag' }).click();
  await expect(dialog).toHaveCount(0);
  await expect(tagList.getByRole('listitem').filter({ hasText: 'Dinner' })).toBeVisible();

  await page.getByRole('button', { name: 'New tag' }).click();
  dialog = page.getByRole('dialog', { name: 'Add a tag' });
  await dialog.getByLabel('New tag name').fill('  dinner  ');
  await dialog.getByRole('button', { name: 'Add tag' }).click();
  await expect(dialog.getByRole('alert')).toHaveText('A tag named "Dinner" already exists.');
  expect(await apiTagNames(page)).toEqual(['Dinner']);
  await dialog.getByRole('button', { name: 'Cancel' }).click();
  await expect(dialog).toHaveCount(0);
  await expect(tagList.getByRole('listitem')).toHaveCount(1);

  await page.getByRole('button', { name: 'New tag' }).click();
  dialog = page.getByRole('dialog', { name: 'Add a tag' });
  await dialog.getByLabel('New tag name').fill('Lunch');
  await dialog.getByRole('button', { name: 'Add tag' }).click();
  await expect(dialog).toHaveCount(0);
  const lunchRow = tagList.getByRole('listitem').filter({ hasText: 'Lunch' });
  await expect(lunchRow).toBeVisible();

  await lunchRow.getByRole('button', { name: 'Rename Lunch' }).click();
  dialog = page.getByRole('dialog', { name: 'Rename Lunch' });
  const renameInput = dialog.getByRole('textbox', { name: 'Name' });
  await renameInput.fill('dinner');
  await dialog.getByRole('button', { name: 'Save' }).click();
  await expect(dialog.getByRole('alert')).toHaveText('A tag named "Dinner" already exists.');
  await expect(renameInput).toHaveValue('dinner');
  expect((await apiTagNames(page)).sort()).toEqual(['Dinner', 'Lunch']);

  await dialog.getByRole('button', { name: 'Cancel' }).click();
  await expect(dialog).toHaveCount(0);
  await deleteTagThroughUi(page, 'Lunch');
  await deleteTagThroughUi(page, 'Dinner');
});
