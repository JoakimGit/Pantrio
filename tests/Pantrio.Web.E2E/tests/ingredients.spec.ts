import { expect, test, type Page } from '@playwright/test';
import { readE2EState } from '../e2e-state';

const state = readE2EState();

async function signIn(page: Page) {
  await page.goto(`${state.spaUrl}/login`);
  await page.getByLabel('Password').fill(state.password);
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page).toHaveURL(`${state.spaUrl}/`);
}

async function openIngredients(page: Page) {
  await signIn(page);
  await page.getByRole('link', { name: 'Ingredients' }).click();
  await expect(page).toHaveURL(`${state.spaUrl}/ingredients`);
  await expect(page.getByRole('heading', { name: 'Ingredients' })).toBeVisible();
}

interface ApiIngredient {
  id: string;
  name: string;
  archived: boolean;
}

async function apiIngredient(page: Page, name: string) {
  return await page.evaluate(
    async ({ apiUrl, name }) => {
      const response = await fetch(`${apiUrl}/api/ingredients`, { credentials: 'include' });
      const payload: unknown = await response.json();
      if (!Array.isArray(payload)) {
        throw new Error('Expected the ingredients response to be an array.');
      }
      const match = payload.find(
        (ingredient): ingredient is { id: string; name: string; archived: boolean } =>
          typeof ingredient === 'object' &&
          ingredient !== null &&
          'name' in ingredient &&
          ingredient.name === name &&
          'archived' in ingredient &&
          typeof ingredient.archived === 'boolean',
      );
      return match ?? null;
    },
    { apiUrl: state.apiUrl, name },
  ) as ApiIngredient | null;
}

test('owner can create, rename, archive, and restore an ingredient through the real API', async ({
  page,
}) => {
  await openIngredients(page);

  const createForm = page.getByRole('form', { name: 'Create ingredient' });
  await createForm.getByLabel('New ingredient name').fill('Tomato');
  await createForm.getByRole('button', { name: 'Add ingredient' }).click();

  const list = page.getByRole('list', { name: 'Ingredients' });
  const tomatoRow = list.getByRole('listitem').filter({ hasText: 'Tomato' }).first();
  await expect(tomatoRow).toBeVisible();
  await expect(createForm.getByLabel('New ingredient name')).toHaveValue('');
  await expect.poll(async () => await apiIngredient(page, 'Tomato')).toEqual(
    expect.objectContaining({ name: 'Tomato', archived: false }),
  );

  await tomatoRow.getByRole('button', { name: 'Edit Tomato' }).click();
  const editForm = page.getByRole('form', { name: 'Edit Tomato' });
  await editForm.getByLabel('Name').fill('Cherry tomato');
  await editForm.getByRole('button', { name: 'Save' }).click();

  const cherryRow = list.getByRole('listitem').filter({ hasText: 'Cherry tomato' });
  await expect(cherryRow).toBeVisible();
  await expect.poll(async () => await apiIngredient(page, 'Cherry tomato')).toEqual(
    expect.objectContaining({ name: 'Cherry tomato', archived: false }),
  );

  await cherryRow.getByRole('button', { name: 'Archive Cherry tomato' }).click();
  await expect(cherryRow).toContainText('Archived');
  await expect(cherryRow.getByRole('button', { name: 'Restore Cherry tomato' })).toBeVisible();
  await expect.poll(async () => (await apiIngredient(page, 'Cherry tomato'))?.archived).toBe(true);

  await cherryRow.getByRole('button', { name: 'Restore Cherry tomato' }).click();
  await expect(cherryRow.getByRole('button', { name: 'Archive Cherry tomato' })).toBeVisible();
  await expect(cherryRow).not.toContainText('Archived');
  await expect.poll(async () => (await apiIngredient(page, 'Cherry tomato'))?.archived).toBe(false);
});

test('ingredient conflicts and validation errors show inline feedback the owner can resolve', async ({
  page,
}) => {
  await openIngredients(page);

  const createForm = page.getByRole('form', { name: 'Create ingredient' });
  await createForm.getByRole('button', { name: 'Add ingredient' }).click();
  await expect(createForm.getByRole('alert')).toHaveText('Name is required.');

  await createForm.getByLabel('New ingredient name').fill('Basil');
  await createForm.getByRole('button', { name: 'Add ingredient' }).click();

  const list = page.getByRole('list', { name: 'Ingredients' });
  await expect(list.getByRole('listitem').filter({ hasText: 'Basil' })).toBeVisible();
  await expect(createForm.getByRole('alert')).toHaveCount(0);

  await createForm.getByLabel('New ingredient name').fill('  basil  ');
  await createForm.getByRole('button', { name: 'Add ingredient' }).click();
  await expect(createForm.getByRole('alert')).toHaveText('An ingredient named "Basil" already exists.');
  expect(await apiIngredient(page, 'basil')).toBeNull();

  await createForm.getByLabel('New ingredient name').fill('Plum tomato');
  await createForm.getByRole('button', { name: 'Add ingredient' }).click();
  const plumTomatoRow = list.getByRole('listitem').filter({ hasText: 'Plum tomato' });
  await expect(plumTomatoRow).toBeVisible();
  await expect(createForm.getByRole('alert')).toHaveCount(0);

  await plumTomatoRow.getByRole('button', { name: 'Edit Plum tomato' }).click();
  const editForm = page.getByRole('form', { name: 'Edit Plum tomato' });
  await editForm.getByLabel('Name').fill('basil');
  await editForm.getByRole('button', { name: 'Save' }).click();
  await expect(editForm.getByRole('alert')).toHaveText('An ingredient named "Basil" already exists.');
  await expect(editForm.getByLabel('Name')).toHaveValue('basil');
  expect(await apiIngredient(page, 'Plum tomato')).toEqual(
    expect.objectContaining({ name: 'Plum tomato' }),
  );

  await editForm.getByRole('button', { name: 'Cancel' }).click();
  await expect(plumTomatoRow.getByRole('form', { name: 'Edit Plum tomato' })).toHaveCount(0);
  await expect(plumTomatoRow).toContainText('Plum tomato');

  await plumTomatoRow.getByRole('button', { name: 'Archive Plum tomato' }).click();
  await expect(plumTomatoRow).toContainText('Archived');

  await createForm.getByLabel('New ingredient name').fill('plum tomato');
  await createForm.getByRole('button', { name: 'Add ingredient' }).click();
  await expect(createForm.getByRole('alert')).toHaveText('An ingredient named "Plum tomato" already exists.');
  expect(await apiIngredient(page, 'plum tomato')).toBeNull();

  await createForm.getByLabel('New ingredient name').fill('Coriander');
  await createForm.getByRole('button', { name: 'Add ingredient' }).click();
  await expect(list.getByRole('listitem').filter({ hasText: 'Coriander' })).toBeVisible();
  await expect(createForm.getByRole('alert')).toHaveCount(0);
});
