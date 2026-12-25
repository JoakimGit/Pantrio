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

  await page.getByRole('button', { name: 'New ingredient' }).click();
  const createDialog = page.getByRole('dialog', { name: 'Add an ingredient' });
  const createForm = createDialog.getByRole('form', { name: 'Create ingredient' });
  await createForm.getByLabel('New ingredient name').fill('Tomato');
  await createForm.getByRole('button', { name: 'Add ingredient' }).click();
  await expect(createDialog).toHaveCount(0);

  const list = page.getByRole('list', { name: 'Ingredients' });
  const tomatoRow = list.getByRole('listitem').filter({ hasText: 'Tomato' }).first();
  await expect(tomatoRow).toBeVisible();
  await expect.poll(async () => await apiIngredient(page, 'Tomato')).toEqual(
    expect.objectContaining({ name: 'Tomato', archived: false }),
  );

  await tomatoRow.getByRole('button', { name: 'Edit Tomato' }).click();
  const editDialog = page.getByRole('dialog', { name: 'Edit Tomato' });
  const editForm = editDialog.getByRole('form', { name: 'Edit Tomato' });
  await editForm.getByRole('textbox', { name: 'Name' }).fill('Cherry tomato');
  await editForm.getByRole('button', { name: 'Save' }).click();
  await expect(editDialog).toHaveCount(0);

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

test('ingredient validation errors and duplicate names show inline feedback', async ({ page }) => {
  await openIngredients(page);

  const list = page.getByRole('list', { name: 'Ingredients' });
  await page.getByRole('button', { name: 'New ingredient' }).click();
  let createDialog = page.getByRole('dialog', { name: 'Add an ingredient' });
  await createDialog.getByRole('button', { name: 'Add ingredient' }).click();
  await expect(createDialog.getByRole('alert')).toHaveText('Name is required.');

  await createDialog.getByLabel('New ingredient name').fill('Basil');
  await createDialog.getByRole('button', { name: 'Add ingredient' }).click();
  await expect(createDialog).toHaveCount(0);
  await expect(list.getByRole('listitem').filter({ hasText: 'Basil' })).toBeVisible();

  await page.getByRole('button', { name: 'New ingredient' }).click();
  createDialog = page.getByRole('dialog', { name: 'Add an ingredient' });
  await createDialog.getByLabel('New ingredient name').fill('Plum tomato');
  await createDialog.getByRole('button', { name: 'Add ingredient' }).click();
  await expect(createDialog).toHaveCount(0);
  const plumTomatoRow = list.getByRole('listitem').filter({ hasText: 'Plum tomato' });
  await expect(plumTomatoRow).toBeVisible();

  // Ingredient conflict handling is intentionally absent: the database unique index rejects duplicate
  // names and the form shows the generic server failure. Do not reimplement 409 conflict messaging.
  const countBeforeDuplicate = await list.getByRole('listitem').count();
  await page.getByRole('button', { name: 'New ingredient' }).click();
  createDialog = page.getByRole('dialog', { name: 'Add an ingredient' });
  await createDialog.getByLabel('New ingredient name').fill('  basil  ');
  await createDialog.getByRole('button', { name: 'Add ingredient' }).click();
  await expect(createDialog.getByRole('alert')).toHaveText(
    'Could not save ingredient: An unexpected error occurred.',
  );
  await createDialog.getByRole('button', { name: 'Cancel' }).click();
  await expect(createDialog).toHaveCount(0);
  await expect(list.getByRole('listitem')).toHaveCount(countBeforeDuplicate);

  await plumTomatoRow.getByRole('button', { name: 'Edit Plum tomato' }).click();
  const editDialog = page.getByRole('dialog', { name: 'Edit Plum tomato' });
  const editForm = editDialog.getByRole('form', { name: 'Edit Plum tomato' });
  const editName = editForm.getByRole('textbox', { name: 'Name' });
  await editName.fill('basil');
  await editForm.getByRole('button', { name: 'Save' }).click();
  await expect(editForm.getByRole('alert')).toHaveText(
    'Could not save ingredient: An unexpected error occurred.',
  );
  await expect(editName).toHaveValue('basil');
  expect(await apiIngredient(page, 'Plum tomato')).toEqual(
    expect.objectContaining({ name: 'Plum tomato' }),
  );

  await editForm.getByRole('button', { name: 'Cancel' }).click();
  await expect(editDialog).toHaveCount(0);
  await expect(plumTomatoRow).toContainText('Plum tomato');

  await plumTomatoRow.getByRole('button', { name: 'Archive Plum tomato' }).click();
  await expect(plumTomatoRow).toContainText('Archived');

  const countBeforeArchivedDuplicate = await list.getByRole('listitem').count();
  await page.getByRole('button', { name: 'New ingredient' }).click();
  createDialog = page.getByRole('dialog', { name: 'Add an ingredient' });
  await createDialog.getByLabel('New ingredient name').fill('plum tomato');
  await createDialog.getByRole('button', { name: 'Add ingredient' }).click();
  await expect(createDialog.getByRole('alert')).toHaveText(
    'Could not save ingredient: An unexpected error occurred.',
  );
  await createDialog.getByRole('button', { name: 'Cancel' }).click();
  await expect(createDialog).toHaveCount(0);
  await expect(list.getByRole('listitem')).toHaveCount(countBeforeArchivedDuplicate);

  await page.getByRole('button', { name: 'New ingredient' }).click();
  createDialog = page.getByRole('dialog', { name: 'Add an ingredient' });
  await createDialog.getByLabel('New ingredient name').fill('Coriander');
  await createDialog.getByRole('button', { name: 'Add ingredient' }).click();
  await expect(createDialog).toHaveCount(0);
  await expect(list.getByRole('listitem').filter({ hasText: 'Coriander' })).toBeVisible();
});
