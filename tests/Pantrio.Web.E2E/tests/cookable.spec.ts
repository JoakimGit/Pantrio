import { expect, test, type Page } from '@playwright/test';
import { readE2EState } from '../e2e-state';

const state = readE2EState();

type RecipeSeedIngredient = { ingredientId: string; quantity: string; unit: string };

interface RecipeSeed {
  title: string;
  rating?: number;
  tagIds: string[];
  ingredients: RecipeSeedIngredient[];
  steps: { instruction: string }[];
}

async function signIn(page: Page) {
  await page.goto(`${state.spaUrl}/login`);
  await page.getByLabel('Password').fill(state.password);
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page).toHaveURL(`${state.spaUrl}/`);
}

async function openCookable(page: Page) {
  await signIn(page);
  await page.getByRole('link', { name: 'Cookables' }).click();
  await expect(page).toHaveURL(`${state.spaUrl}/cook`);
  await expect(page.getByRole('heading', { name: 'What can I cook' })).toBeVisible();
}

async function createIngredientViaApi(page: Page, name: string) {
  return (await page.evaluate(
    async ({ apiUrl, name }) => {
      const response = await fetch(`${apiUrl}/api/ingredients`, {
        method: 'POST',
        credentials: 'include',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ name }),
      });
      if (!response.ok) {
        throw new Error(`Failed to create ingredient: ${response.status}`);
      }
      const payload: unknown = await response.json();
      if (
        typeof payload !== 'object' ||
        payload === null ||
        !('id' in payload) ||
        typeof payload.id !== 'string'
      ) {
        throw new Error('Expected the ingredient response to include an id.');
      }
      return payload.id;
    },
    { apiUrl: state.apiUrl, name },
  )) as string;
}

async function createRecipeViaApi(page: Page, recipe: RecipeSeed) {
  await page.evaluate(
    async ({ apiUrl, recipe }) => {
      const body = new FormData();
      body.append('recipe', JSON.stringify(recipe));
      const response = await fetch(`${apiUrl}/api/recipes`, {
        method: 'POST',
        credentials: 'include',
        body,
      });
      if (!response.ok) {
        throw new Error(`Failed to create recipe: ${response.status}`);
      }
    },
    { apiUrl: state.apiUrl, recipe },
  );
}

async function createInventoryItemViaApi(
  page: Page,
  item: { ingredientId: string; quantity: string; unit: string },
) {
  await page.evaluate(
    async ({ apiUrl, item }) => {
      const response = await fetch(`${apiUrl}/api/inventory`, {
        method: 'POST',
        credentials: 'include',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(item),
      });
      if (!response.ok) {
        throw new Error(`Failed to create inventory item: ${response.status}`);
      }
    },
    { apiUrl: state.apiUrl, item },
  );
}

async function cleanupCookableData(page: Page) {
  await page.evaluate(async (apiUrl) => {
    const recipesResponse = await fetch(`${apiUrl}/api/recipes`, { credentials: 'include' });
    if (recipesResponse.ok) {
      const recipes: unknown = await recipesResponse.json();
      if (Array.isArray(recipes)) {
        for (const recipe of recipes) {
          if (
            typeof recipe === 'object' &&
            recipe !== null &&
            'id' in recipe &&
            typeof recipe.id === 'string' &&
            'title' in recipe &&
            typeof recipe.title === 'string' &&
            recipe.title.startsWith('Cookable ')
          ) {
            await fetch(`${apiUrl}/api/recipes/${recipe.id}`, {
              method: 'DELETE',
              credentials: 'include',
            });
          }
        }
      }
    }

    const inventoryResponse = await fetch(`${apiUrl}/api/inventory`, { credentials: 'include' });
    if (inventoryResponse.ok) {
      const items: unknown = await inventoryResponse.json();
      if (Array.isArray(items)) {
        for (const item of items) {
          if (
            typeof item === 'object' &&
            item !== null &&
            'id' in item &&
            typeof item.id === 'string' &&
            'ingredientName' in item &&
            typeof item.ingredientName === 'string' &&
            item.ingredientName.startsWith('Cookable ')
          ) {
            await fetch(`${apiUrl}/api/inventory/${item.id}`, {
              method: 'DELETE',
              credentials: 'include',
            });
          }
        }
      }
    }
  }, state.apiUrl);
}

function cookableEntries(page: Page) {
  return page.getByRole('list', { name: 'Cookable recipes' }).locator(':scope > li');
}

function cookableEntry(page: Page, title: string) {
  return cookableEntries(page).filter({ hasText: title });
}

test('what can I cook ranks recipes, shows shortfalls, and refreshes after inventory changes through the real API', async ({
  page,
}) => {
  await openCookable(page);

  try {
    const alphaId = await createIngredientViaApi(page, 'Cookable Alpha');
    const betaId = await createIngredientViaApi(page, 'Cookable Beta');
    const gammaId = await createIngredientViaApi(page, 'Cookable Gamma');
    const deltaId = await createIngredientViaApi(page, 'Cookable Delta');
    const epsilonId = await createIngredientViaApi(page, 'Cookable Epsilon');
    const zetaId = await createIngredientViaApi(page, 'Cookable Zeta');
    const etaId = await createIngredientViaApi(page, 'Cookable Eta');

    await createRecipeViaApi(page, {
      title: 'Cookable Ready Soup',
      rating: 5,
      tagIds: [],
      ingredients: [
        { ingredientId: alphaId, quantity: '500', unit: 'g' },
        { ingredientId: betaId, quantity: '2', unit: 'tbsp' },
      ],
      steps: [{ instruction: 'Simmer.' }],
    });
    await createRecipeViaApi(page, {
      title: 'Cookable One Missing',
      tagIds: [],
      ingredients: [{ ingredientId: gammaId, quantity: '500', unit: 'g' }],
      steps: [{ instruction: 'Boil.' }],
    });
    await createRecipeViaApi(page, {
      title: 'Cookable Two Missing',
      tagIds: [],
      ingredients: [
        { ingredientId: deltaId, quantity: '2', unit: 'l' },
        { ingredientId: alphaId, quantity: '2', unit: 'kg' },
      ],
      steps: [{ instruction: 'Combine.' }],
    });
    await createRecipeViaApi(page, {
      title: 'Cookable Too Many Missing',
      tagIds: [],
      ingredients: [
        { ingredientId: gammaId, quantity: '1', unit: 'kg' },
        { ingredientId: deltaId, quantity: '1', unit: 'kg' },
        { ingredientId: epsilonId, quantity: '1', unit: 'kg' },
        { ingredientId: zetaId, quantity: '1', unit: 'kg' },
        { ingredientId: etaId, quantity: '1', unit: 'kg' },
      ],
      steps: [{ instruction: 'Wish for it.' }],
    });

    await createInventoryItemViaApi(page, { ingredientId: alphaId, quantity: '1', unit: 'kg' });
    await createInventoryItemViaApi(page, { ingredientId: betaId, quantity: '2', unit: 'tbsp' });
    await createInventoryItemViaApi(page, { ingredientId: gammaId, quantity: '200', unit: 'g' });

    await page.reload();
    await expect(page.getByRole('heading', { name: 'What can I cook' })).toBeVisible();

    const rankedTitles = await cookableEntries(page).evaluateAll((entries) =>
      entries
        .map((entry) => entry.querySelector('h3 a')?.textContent?.trim() ?? '')
        .filter((title) => title.startsWith('Cookable ')),
    );
    expect(rankedTitles).toEqual([
      'Cookable Ready Soup',
      'Cookable One Missing',
      'Cookable Two Missing',
    ]);
    await expect(page.getByText('Cookable Too Many Missing')).toHaveCount(0);

    const readyEntry = cookableEntry(page, 'Cookable Ready Soup');
    await expect(readyEntry).toContainText('Can cook now');
    await expect(readyEntry).toContainText('0 missing ingredients');
    await expect(readyEntry.getByRole('img', { name: 'Rated 5 out of 5' })).toBeVisible();
    await expect(readyEntry.getByRole('list')).toHaveCount(0);

    const oneMissingEntry = cookableEntry(page, 'Cookable One Missing');
    await expect(oneMissingEntry).not.toContainText('Can cook now');
    await expect(oneMissingEntry).toContainText('1 missing ingredient');
    const oneMissingList = oneMissingEntry.getByRole('list', {
      name: 'Missing ingredients for Cookable One Missing',
    });
    await expect(oneMissingList.getByRole('listitem')).toHaveCount(1);
    await expect(oneMissingList.getByRole('listitem')).toContainText('Cookable Gamma');
    await expect(oneMissingList.getByRole('listitem')).toContainText('short by 300 g');

    const twoMissingEntry = cookableEntry(page, 'Cookable Two Missing');
    await expect(twoMissingEntry).not.toContainText('Can cook now');
    await expect(twoMissingEntry).toContainText('2 missing ingredients');
    const twoMissingList = twoMissingEntry.getByRole('list', {
      name: 'Missing ingredients for Cookable Two Missing',
    });
    const twoMissingItems = twoMissingList.getByRole('listitem');
    await expect(twoMissingItems).toHaveCount(2);
    await expect(twoMissingItems.nth(0)).toContainText('Cookable Alpha');
    await expect(twoMissingItems.nth(0)).toContainText('short by 1 kg');
    await expect(twoMissingItems.nth(1)).toContainText('Cookable Delta');
    await expect(twoMissingItems.nth(1)).toContainText('short by 2 l');

    await page.getByRole('link', { name: 'Inventory' }).click();
    await expect(page).toHaveURL(`${state.spaUrl}/inventory`);
    await expect(page.getByRole('heading', { name: 'Inventory' })).toBeVisible();
    await page.getByRole('button', { name: 'New inventory item' }).click();
    const dialog = page.getByRole('dialog', { name: 'Add an inventory item' });
    const form = dialog.getByRole('form', { name: 'Add inventory item' });
    await form.getByLabel('Ingredient').selectOption({ label: 'Cookable Gamma' });
    await form.getByLabel('Quantity').fill('800');
    await form.getByLabel('Unit').selectOption('g');
    await form.getByRole('button', { name: 'Add item' }).click();
    await expect(dialog).toHaveCount(0);
    await expect(page.getByRole('status')).toContainText(
      'Merged with the existing Cookable Gamma item; quantity is now 1000 g.',
    );

    await page.getByRole('link', { name: 'Cookables' }).click();
    await expect(page).toHaveURL(`${state.spaUrl}/cook`);
    await expect(page.getByRole('heading', { name: 'What can I cook' })).toBeVisible();

    await expect(cookableEntry(page, 'Cookable One Missing')).toContainText('Can cook now');
    await expect(cookableEntry(page, 'Cookable One Missing')).toContainText('0 missing ingredients');

    const updatedTwoMissing = cookableEntry(page, 'Cookable Two Missing');
    await expect(updatedTwoMissing).toContainText('2 missing ingredients');
    const updatedMissingList = updatedTwoMissing.getByRole('list', {
      name: 'Missing ingredients for Cookable Two Missing',
    });
    const updatedMissingItems = updatedMissingList.getByRole('listitem');
    await expect(updatedMissingItems).toHaveCount(2);
    await expect(updatedMissingItems.nth(0)).toContainText('Cookable Alpha');
    await expect(updatedMissingItems.nth(0)).toContainText('short by 1 kg');
    await expect(updatedMissingItems.nth(1)).toContainText('Cookable Delta');
    await expect(updatedMissingItems.nth(1)).toContainText('short by 2 l');
  } finally {
    await cleanupCookableData(page);
  }
});
