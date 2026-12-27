import { expect, test, type Page } from '@playwright/test';
import { readE2EState } from '../e2e-state';

const state = readE2EState();

interface ApiRecipeTag {
  id: string;
  name: string;
}

interface ApiRecipeIngredient {
  id: string;
  position: number;
  ingredientId: string;
  ingredientName: string;
  quantity: string;
  unit: string;
  note?: string;
}

interface ApiRecipeStep {
  id: string;
  position: number;
  instruction: string;
  photoId?: string;
  photoUrl?: string;
}

interface ApiRecipe {
  id: string;
  title: string;
  rating?: number;
  prepTimeMinutes?: number;
  cookTimeMinutes?: number;
  servings?: number;
  notes?: string;
  tags: ApiRecipeTag[];
  coverPhotoId?: string;
  coverPhotoUrl?: string;
  ingredients: ApiRecipeIngredient[];
  steps: ApiRecipeStep[];
  createdAt: string;
  updatedAt: string;
}

type RecipeSeedIngredient =
  | { ingredientId: string; quantity: string; unit: string; note?: string }
  | { sectionBreak: true };

interface RecipeSeed {
  title: string;
  rating?: number;
  tagIds: string[];
  ingredients: RecipeSeedIngredient[];
  steps: { id?: string; instruction: string }[];
  notes?: string;
}

async function signIn(page: Page) {
  await page.goto(`${state.spaUrl}/login`);
  await page.getByLabel('Password').fill(state.password);
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page).toHaveURL(`${state.spaUrl}/`);
}

async function openRecipes(page: Page) {
  await signIn(page);
  await page.getByRole('link', { name: 'Recipes' }).click();
  await expect(page).toHaveURL(`${state.spaUrl}/recipes`);
  await expect(page.getByRole('heading', { name: 'Recipes' })).toBeVisible();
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

async function createTagViaApi(page: Page, name: string) {
  return (await page.evaluate(
    async ({ apiUrl, name }) => {
      const response = await fetch(`${apiUrl}/api/tags`, {
        method: 'POST',
        credentials: 'include',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ name }),
      });
      if (!response.ok) {
        throw new Error(`Failed to create tag: ${response.status}`);
      }
      const payload: unknown = await response.json();
      if (
        typeof payload !== 'object' ||
        payload === null ||
        !('id' in payload) ||
        typeof payload.id !== 'string'
      ) {
        throw new Error('Expected the tag response to include an id.');
      }
      return payload.id;
    },
    { apiUrl: state.apiUrl, name },
  )) as string;
}

async function deleteTagThroughApi(page: Page, name: string) {
  await page.evaluate(
    async ({ apiUrl, name }) => {
      const listResponse = await fetch(`${apiUrl}/api/tags`, { credentials: 'include' });
      const payload: unknown = await listResponse.json();
      if (!Array.isArray(payload)) {
        return;
      }
      for (const tag of payload) {
        if (
          typeof tag === 'object' &&
          tag !== null &&
          'id' in tag &&
          typeof tag.id === 'string' &&
          'name' in tag &&
          tag.name === name
        ) {
          await fetch(`${apiUrl}/api/tags/${tag.id}`, {
            method: 'DELETE',
            credentials: 'include',
          });
        }
      }
    },
    { apiUrl: state.apiUrl, name },
  );
}

async function createRecipeViaApi(page: Page, recipe: RecipeSeed) {
  return (await page.evaluate(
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
      return (await response.json()) as unknown;
    },
    { apiUrl: state.apiUrl, recipe },
  )) as ApiRecipe;
}

async function updateRecipeViaApi(page: Page, id: string, recipe: RecipeSeed) {
  return (await page.evaluate(
    async ({ apiUrl, id, recipe }) => {
      const response = await fetch(`${apiUrl}/api/recipes/${id}`, {
        method: 'PUT',
        credentials: 'include',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(recipe),
      });
      if (!response.ok) {
        throw new Error(`Failed to update recipe: ${response.status}`);
      }
      return (await response.json()) as unknown;
    },
    { apiUrl: state.apiUrl, id, recipe },
  )) as ApiRecipe;
}

async function getRecipeViaApi(page: Page, id: string) {
  return (await page.evaluate(
    async ({ apiUrl, id }) => {
      const response = await fetch(`${apiUrl}/api/recipes/${id}`, { credentials: 'include' });
      if (!response.ok) {
        throw new Error(`Failed to load recipe: ${response.status}`);
      }
      return (await response.json()) as unknown;
    },
    { apiUrl: state.apiUrl, id },
  )) as ApiRecipe;
}

async function deleteRecipeStatusViaApi(page: Page, id: string) {
  return (await page.evaluate(
    async ({ apiUrl, id }) => {
      const response = await fetch(`${apiUrl}/api/recipes/${id}`, {
        method: 'DELETE',
        credentials: 'include',
      });
      return response.status;
    },
    { apiUrl: state.apiUrl, id },
  )) as number;
}

test('owner can create, edit, and delete a recipe with inline ingredient and tag creation through the real API', async ({
  page,
}) => {
  await openRecipes(page);

  await createTagViaApi(page, 'Existing Tag');

  await page.getByRole('link', { name: 'New recipe' }).click();
  await expect(page).toHaveURL(`${state.spaUrl}/recipes/new`);
  await expect(page.getByRole('heading', { name: 'New recipe' })).toBeVisible();

  const form = page.getByRole('form', { name: 'Create recipe' });
  await form.getByRole('button', { name: 'Create recipe' }).click();
  await expect(form.getByText('Title is required.')).toBeVisible();
  await expect(form.getByText('Select an ingredient.')).toBeVisible();
  await expect(form.getByText('Instruction is required.')).toBeVisible();

  await form.getByLabel('Title').fill('Tomato soup');
  await form.getByLabel('Rating').selectOption('5');
  await form.getByLabel('Prep time (minutes)').fill('15');
  await form.getByLabel('Cook time (minutes)').fill('30');
  await form.getByLabel('Servings').fill('4');
  await form.getByLabel('Notes').fill('Blend before serving.');

  await form.getByLabel('New tag name').fill('existing tag');
  await form.getByRole('button', { name: 'Create tag' }).click();
  await expect(form.getByText('A tag named "Existing Tag" already exists.')).toBeVisible();

  await form.getByLabel('New tag name').fill('Weeknight');
  await form.getByRole('button', { name: 'Create tag' }).click();
  await expect(form.getByRole('checkbox', { name: 'Weeknight' })).toBeChecked();
  await expect(form.getByLabel('New tag name')).toHaveValue('');
  await expect(form.getByLabel('New tag name')).toBeVisible();

  await form.getByLabel('New tag name').fill('Weekend');
  await form.getByRole('button', { name: 'Create tag' }).click();
  await expect(form.getByRole('checkbox', { name: 'Weekend' })).toBeChecked();

  const line1 = form.getByRole('group', { name: 'Ingredient line 1' });
  await form.getByRole('button', { name: 'Create new ingredient' }).click();
  await form.getByLabel('New ingredient name').fill('Soup Tomato');
  await form.getByRole('button', { name: 'Create ingredient' }).click();
  await expect(form.getByLabel('New ingredient name')).toHaveCount(0);
  await expect(line1.getByLabel('Ingredient').locator('option:checked')).toHaveText('Soup Tomato');
  await line1.getByLabel('Quantity').fill('500');
  await line1.getByLabel('Unit').selectOption('g');
  await line1.getByLabel('Note').fill('Diced');

  await form.getByRole('button', { name: 'Add empty line' }).click();
  await expect(form.getByRole('group', { name: 'Empty line 1' })).toBeVisible();
  await form.getByRole('button', { name: 'Add ingredient line' }).click();
  const line2 = form.getByRole('group', { name: 'Ingredient line 2' });
  await line2.getByLabel('Ingredient').selectOption({ label: 'Soup Tomato' });
  await line2.getByLabel('Quantity').fill('2');
  await line2.getByLabel('Unit').selectOption('l');

  const emptyLine = form.getByRole('group', { name: 'Empty line 1' });
  await expect(line1.getByRole('button', { name: 'Move up' })).toBeDisabled();
  await expect(line2.getByRole('button', { name: 'Move down' })).toBeDisabled();
  await emptyLine.getByRole('button', { name: 'Move down' }).click();
  await expect(emptyLine.getByRole('button', { name: 'Move down' })).toBeDisabled();
  await form.getByRole('group', { name: 'Ingredient line 2' }).getByRole('button', { name: 'Move up' }).click();
  await expect(form.getByRole('group', { name: 'Ingredient line 1' }).getByLabel('Quantity')).toHaveValue('2');
  await expect(form.getByRole('group', { name: 'Ingredient line 2' }).getByLabel('Quantity')).toHaveValue('500');
  await form.getByRole('group', { name: 'Ingredient line 2' }).getByRole('button', { name: 'Move up' }).click();
  await emptyLine.getByRole('button', { name: 'Move up' }).click();
  await expect(form.getByRole('group', { name: 'Ingredient line 1' }).getByLabel('Quantity')).toHaveValue('500');
  await expect(emptyLine.getByRole('button', { name: 'Move down' })).toBeEnabled();

  await form.getByRole('group', { name: 'Step 1' }).getByLabel('Instruction').fill('Chop the tomatoes.');
  await form.getByRole('button', { name: 'Add step' }).click();
  await form.getByRole('group', { name: 'Step 2' }).getByLabel('Instruction').fill('Simmer until soft.');
  await form.getByRole('button', { name: 'Add step' }).click();
  await form.getByRole('group', { name: 'Step 3' }).getByLabel('Instruction').fill('Serve hot.');

  await form.getByRole('group', { name: 'Step 2' }).getByRole('button', { name: 'Move up' }).click();
  await expect(form.getByRole('group', { name: 'Step 1' }).getByLabel('Instruction')).toHaveValue(
    'Simmer until soft.',
  );
  await expect(form.getByRole('group', { name: 'Step 2' }).getByLabel('Instruction')).toHaveValue(
    'Chop the tomatoes.',
  );
  await form.getByRole('group', { name: 'Step 3' }).getByRole('button', { name: 'Remove step' }).click();
  await expect(form.getByRole('group', { name: 'Step 3' })).toHaveCount(0);

  await form.getByRole('button', { name: 'Create recipe' }).click();
  await expect(page).toHaveURL(/\/recipes\/[0-9a-f-]{36}$/);
  await expect(page.getByRole('heading', { name: 'Tomato soup' })).toBeVisible();

  const recipeId = new URL(page.url()).pathname.split('/').pop() ?? '';
  await page.getByRole('link', { name: 'Back to recipes' }).click();
  await expect(page).toHaveURL(`${state.spaUrl}/recipes`);
  await page.getByRole('link', { name: 'Tomato soup' }).click();
  await expect(page).toHaveURL(`${state.spaUrl}/recipes/${recipeId}`);
  await expect(page.getByRole('heading', { name: 'Tomato soup' })).toBeVisible();

  const created = await getRecipeViaApi(page, recipeId);
  expect(created).toMatchObject({
    title: 'Tomato soup',
    rating: 5,
    prepTimeMinutes: 15,
    cookTimeMinutes: 30,
    servings: 4,
    notes: 'Blend before serving.',
  });
  expect(created.tags.map((tag) => tag.name).sort()).toEqual(['Weekend', 'Weeknight']);
  expect(created.ingredients).toHaveLength(2);
  expect(created.ingredients[0]).toMatchObject({
    position: 1,
    ingredientName: 'Soup Tomato',
    quantity: '500.000000',
    unit: 'g',
    note: 'Diced',
  });
  expect(created.ingredients[1]).toMatchObject({
    position: 3,
    ingredientName: 'Soup Tomato',
    quantity: '2000.000000',
    unit: 'ml',
  });
  expect(created.ingredients[1].note).toBeUndefined();
  expect(created.steps.map((step) => [step.position, step.instruction])).toEqual([
    [1, 'Simmer until soft.'],
    [2, 'Chop the tomatoes.'],
  ]);
  const originalStepIds = { simmer: created.steps[0].id, chop: created.steps[1].id };

  const detailsRegion = page.getByRole('region', { name: 'Details' });
  const details = page.getByRole('list', { name: 'Recipe details' });
  await expect(details).toContainText('Rating: 5/5');
  await expect(details).toContainText('Prep time: 15 minutes');
  await expect(details).toContainText('Cook time: 30 minutes');
  await expect(details).toContainText('Servings: 4');
  await expect(page.getByText('Blend before serving.')).toBeVisible();
  await expect(page.getByRole('heading', { name: 'Tags' })).toHaveCount(0);
  const detailTags = detailsRegion.getByRole('list', { name: 'Recipe tags' }).getByRole('listitem');
  await expect(detailTags).toHaveCount(2);
  await expect(detailTags.nth(0)).toHaveText('Weekend');
  await expect(detailTags.nth(1)).toHaveText('Weeknight');
  const detailIngredientList = page.getByRole('list', { name: 'Recipe ingredients' });
  const detailIngredients = detailIngredientList.getByRole('listitem');
  await expect(detailIngredients).toHaveCount(2);
  await expect(detailIngredients.nth(0)).toContainText('500 g');
  await expect(detailIngredients.nth(0)).toContainText('Soup Tomato');
  await expect(detailIngredients.nth(0)).toContainText('(Diced)');
  await expect(detailIngredients.nth(1)).toContainText('2 l');
  await expect(detailIngredients.nth(1)).not.toContainText('2000');
  await expect(detailIngredients.nth(1)).toContainText('Soup Tomato');
  await expect(detailIngredientList.getByRole('separator')).toHaveCount(1);
  const detailSteps = page.getByRole('list', { name: 'Recipe steps' }).getByRole('listitem');
  await expect(detailSteps).toHaveCount(2);
  await expect(detailSteps.nth(0)).toHaveText('Simmer until soft.');
  await expect(detailSteps.nth(1)).toHaveText('Chop the tomatoes.');

  await page.getByRole('link', { name: 'Edit' }).click();
  await expect(page).toHaveURL(`${state.spaUrl}/recipes/${recipeId}/edit`);
  await expect(page.getByRole('heading', { name: 'Edit Tomato soup' })).toBeVisible();

  const editForm = page.getByRole('form', { name: 'Edit Tomato soup' });
  await expect(editForm.getByLabel('Title')).toHaveValue('Tomato soup');
  await expect(editForm.getByLabel('Rating')).toHaveValue('5');
  await expect(editForm.getByLabel('Prep time (minutes)')).toHaveValue('15');
  await expect(editForm.getByLabel('Cook time (minutes)')).toHaveValue('30');
  await expect(editForm.getByLabel('Servings')).toHaveValue('4');
  await expect(editForm.getByLabel('Notes')).toHaveValue('Blend before serving.');
  await expect(editForm.getByRole('checkbox', { name: 'Weeknight' })).toBeChecked();
  await expect(editForm.getByRole('checkbox', { name: 'Weekend' })).toBeChecked();
  const editLine1 = editForm.getByRole('group', { name: 'Ingredient line 1' });
  await expect(editLine1.getByLabel('Ingredient').locator('option:checked')).toHaveText('Soup Tomato');
  await expect(editLine1.getByLabel('Quantity')).toHaveValue('500');
  await expect(editLine1.getByLabel('Unit')).toHaveValue('g');
  await expect(editLine1.getByLabel('Note')).toHaveValue('Diced');
  await expect(editForm.getByRole('group', { name: 'Empty line 1' })).toBeVisible();
  const existingLine2 = editForm.getByRole('group', { name: 'Ingredient line 2' });
  await expect(existingLine2.getByLabel('Ingredient').locator('option:checked')).toHaveText('Soup Tomato');
  await expect(existingLine2.getByLabel('Quantity')).toHaveValue('2');
  await expect(existingLine2.getByLabel('Unit')).toHaveValue('l');
  await expect(editForm.getByRole('group', { name: 'Step 1' }).getByLabel('Instruction')).toHaveValue(
    'Simmer until soft.',
  );
  await expect(editForm.getByRole('group', { name: 'Step 2' }).getByLabel('Instruction')).toHaveValue(
    'Chop the tomatoes.',
  );

  await editForm.getByLabel('Title').fill('Roasted tomato soup');
  await editForm.getByLabel('Rating').selectOption('4');
  await editForm.getByLabel('Prep time (minutes)').fill('20');
  await editForm.getByLabel('Cook time (minutes)').fill('40');
  await editForm.getByLabel('Servings').fill('6');
  await editForm.getByLabel('Notes').fill('Roast first.');
  await editForm.getByRole('checkbox', { name: 'Weekend' }).click();
  await expect(editForm.getByRole('checkbox', { name: 'Weekend' })).not.toBeChecked();
  await editForm.getByLabel('New tag name').fill('Holiday');
  await editForm.getByRole('button', { name: 'Create tag' }).click();
  await expect(editForm.getByRole('checkbox', { name: 'Holiday' })).toBeChecked();
  await expect(editForm.getByLabel('New tag name')).toBeVisible();

  await editLine1.getByLabel('Quantity').fill('750');
  await editForm.getByRole('group', { name: 'Ingredient line 2' }).getByRole('button', { name: 'Remove', exact: true }).click();
  await expect(editForm.getByRole('group', { name: 'Ingredient line 2' })).toHaveCount(0);
  await editForm.getByRole('button', { name: 'Add ingredient line' }).click();
  const editLine2 = editForm.getByRole('group', { name: 'Ingredient line 2' });
  await editForm.getByRole('button', { name: 'Create new ingredient' }).click();
  await editForm.getByLabel('New ingredient name').fill('Roast Garlic');
  await editForm.getByRole('button', { name: 'Create ingredient' }).click();
  await expect(editLine2.getByLabel('Ingredient').locator('option:checked')).toHaveText('Roast Garlic');
  await editLine2.getByLabel('Quantity').fill('2');
  await editLine2.getByLabel('Unit').selectOption('piece');

  await editForm.getByRole('button', { name: 'Create new ingredient' }).click();
  await editForm.getByLabel('New ingredient name').fill('Bay Leaf');
  await editForm.getByRole('button', { name: 'Create ingredient' }).click();
  const editLine3 = editForm.getByRole('group', { name: 'Ingredient line 3' });
  await expect(editLine3.getByLabel('Ingredient').locator('option:checked')).toHaveText('Bay Leaf');
  await editLine3.getByRole('button', { name: 'Remove', exact: true }).click();
  await expect(editForm.getByRole('group', { name: 'Ingredient line 3' })).toHaveCount(0);

  await editForm.getByRole('group', { name: 'Step 2' }).getByRole('button', { name: 'Move up' }).click();
  await expect(editForm.getByRole('group', { name: 'Step 1' }).getByLabel('Instruction')).toHaveValue(
    'Chop the tomatoes.',
  );
  await expect(editForm.getByRole('group', { name: 'Step 2' }).getByLabel('Instruction')).toHaveValue(
    'Simmer until soft.',
  );
  await editForm.getByRole('button', { name: 'Add step' }).click();
  await editForm.getByRole('group', { name: 'Step 3' }).getByLabel('Instruction').fill('Blend and serve.');

  await editForm.getByRole('button', { name: 'Save recipe' }).click();
  await expect(page).toHaveURL(`${state.spaUrl}/recipes/${recipeId}`);
  await expect(page.getByRole('heading', { name: 'Roasted tomato soup' })).toBeVisible();

  const updated = await getRecipeViaApi(page, recipeId);
  expect(updated).toMatchObject({
    title: 'Roasted tomato soup',
    rating: 4,
    prepTimeMinutes: 20,
    cookTimeMinutes: 40,
    servings: 6,
    notes: 'Roast first.',
    createdAt: created.createdAt,
  });
  expect(Date.parse(updated.updatedAt)).toBeGreaterThan(Date.parse(created.updatedAt));
  expect(updated.tags.map((tag) => tag.name).sort()).toEqual(['Holiday', 'Weeknight']);
  expect(updated.ingredients).toHaveLength(2);
  expect(updated.ingredients[0]).toMatchObject({
    position: 1,
    ingredientName: 'Soup Tomato',
    quantity: '750.000000',
    unit: 'g',
    note: 'Diced',
  });
  expect(updated.ingredients[1]).toMatchObject({
    position: 3,
    ingredientName: 'Roast Garlic',
    quantity: '2.000000',
    unit: 'piece',
  });
  expect(updated.ingredients[1].note).toBeUndefined();
  expect(updated.steps.map((step) => [step.position, step.instruction])).toEqual([
    [1, 'Chop the tomatoes.'],
    [2, 'Simmer until soft.'],
    [3, 'Blend and serve.'],
  ]);
  expect(updated.steps[0].id).toBe(originalStepIds.chop);
  expect(updated.steps[1].id).toBe(originalStepIds.simmer);
  expect(updated.steps[2].id).not.toBe(originalStepIds.chop);
  expect(updated.steps[2].id).not.toBe(originalStepIds.simmer);

  const updatedDetails = page.getByRole('list', { name: 'Recipe details' });
  await expect(updatedDetails).toContainText('Rating: 4/5');
  await expect(updatedDetails).toContainText('Prep time: 20 minutes');
  await expect(updatedDetails).toContainText('Cook time: 40 minutes');
  await expect(updatedDetails).toContainText('Servings: 6');
  await expect(page.getByText('Roast first.')).toBeVisible();
  const updatedSteps = page.getByRole('list', { name: 'Recipe steps' }).getByRole('listitem');
  await expect(updatedSteps).toHaveCount(3);
  await expect(updatedSteps.nth(0)).toHaveText('Chop the tomatoes.');
  await expect(updatedSteps.nth(1)).toHaveText('Simmer until soft.');
  await expect(updatedSteps.nth(2)).toHaveText('Blend and serve.');
  const updatedIngredientList = page.getByRole('list', { name: 'Recipe ingredients' });
  const updatedIngredients = updatedIngredientList.getByRole('listitem');
  await expect(updatedIngredients).toHaveCount(2);
  await expect(updatedIngredients.nth(0)).toContainText('750 g');
  await expect(updatedIngredients.nth(1)).toContainText('2 piece');
  await expect(updatedIngredientList.getByRole('separator')).toHaveCount(1);

  await page.getByRole('button', { name: 'Delete' }).click();
  await expect(page.getByText('Delete recipe "Roasted tomato soup"? This cannot be undone.')).toBeVisible();
  await page.getByRole('button', { name: 'Cancel' }).click();
  await expect(page.getByRole('button', { name: 'Confirm delete' })).toHaveCount(0);

  await page.getByRole('button', { name: 'Delete' }).click();
  await page.getByRole('button', { name: 'Confirm delete' }).click();
  await expect(page).toHaveURL(`${state.spaUrl}/recipes`);
  await expect(page.getByRole('list', { name: 'Recipes' }).getByRole('listitem')).toHaveCount(0);
  expect(await deleteRecipeStatusViaApi(page, recipeId)).toBe(404);

  for (const name of ['Existing Tag', 'Weeknight', 'Weekend', 'Holiday']) {
    await deleteTagThroughApi(page, name);
  }
});

test('recipe list filtering and sorting persist in validated URL search params through the real API', async ({
  page,
}) => {
  await openRecipes(page);

  const courseTagId = await createTagViaApi(page, 'Filter Course');
  const seasonTagId = await createTagViaApi(page, 'Filter Season');
  const tomatoId = await createIngredientViaApi(page, 'Filter Tomato');

  const apple = await createRecipeViaApi(page, {
    title: 'Apple pie',
    rating: 4,
    tagIds: [seasonTagId],
    ingredients: [{ ingredientId: tomatoId, quantity: '1', unit: 'piece' }],
    steps: [{ instruction: 'Bake.' }],
  });
  await page.waitForTimeout(25);
  const zucchini = await createRecipeViaApi(page, {
    title: 'Zucchini soup',
    tagIds: [courseTagId],
    ingredients: [{ ingredientId: tomatoId, quantity: '500', unit: 'g' }],
    steps: [{ instruction: 'Simmer.' }],
  });
  await page.waitForTimeout(25);
  const milk = await createRecipeViaApi(page, {
    title: 'Milk soup',
    tagIds: [],
    ingredients: [{ ingredientId: tomatoId, quantity: '250', unit: 'ml' }],
    steps: [{ instruction: 'Heat.' }],
  });
  void zucchini;
  void milk;

  await page.reload();
  const rows = page.getByRole('list', { name: 'Recipes' }).getByRole('listitem');
  await expect(rows).toHaveCount(3);
  await expect(rows.nth(0)).toContainText('Apple pie');
  await expect(rows.nth(0).getByRole('img', { name: 'Rated 4 out of 5' })).toBeVisible();
  await expect(rows.nth(0).getByRole('group', { name: 'Tags for Apple pie' })).toBeVisible();
  await expect(rows.nth(1)).toContainText('Milk soup');
  await expect(rows.nth(2)).toContainText('Zucchini soup');
  await expect(page.getByLabel('Sort by')).toHaveValue('title');

  await page.getByLabel('Filter by tag').selectOption({ label: 'Filter Course' });
  await expect.poll(() => new URL(page.url()).searchParams.get('tag')).toBe(courseTagId);
  await expect(rows).toHaveCount(1);
  await expect(rows.nth(0)).toContainText('Zucchini soup');
  await page.reload();
  await expect(page.getByLabel('Filter by tag')).toHaveValue(courseTagId);
  await expect(rows).toHaveCount(1);

  await page.getByLabel('Filter by tag').selectOption('');
  await expect.poll(() => new URL(page.url()).searchParams.get('tag')).toBeNull();
  await expect(rows).toHaveCount(3);

  await page.getByLabel('Filter by title').fill('soup');
  await expect.poll(() => new URL(page.url()).searchParams.get('title')).toBe('soup');
  await expect(rows).toHaveCount(2);
  await expect(rows.nth(0)).toContainText('Milk soup');
  await expect(rows.nth(1)).toContainText('Zucchini soup');
  await page.reload();
  await expect(page.getByLabel('Filter by title')).toHaveValue('soup');
  await expect(rows).toHaveCount(2);

  await rows.nth(0).getByRole('link', { name: 'Milk soup' }).click();
  await expect(page).toHaveURL(/\/recipes\/[0-9a-f-]{36}$/);
  await page.goBack();
  await expect.poll(() => new URL(page.url()).searchParams.get('title')).toBe('soup');
  await expect(page.getByLabel('Filter by title')).toHaveValue('soup');
  await expect(rows).toHaveCount(2);

  await page.getByLabel('Filter by title').fill('');
  await expect.poll(() => new URL(page.url()).searchParams.get('title')).toBeNull();
  await page.getByLabel('Sort by').selectOption('updated');
  await expect.poll(() => new URL(page.url()).searchParams.get('sort')).toBe('updated');
  await expect(rows.nth(0)).toContainText('Milk soup');
  await expect(rows.nth(1)).toContainText('Zucchini soup');
  await expect(rows.nth(2)).toContainText('Apple pie');
  await page.reload();
  await expect(page.getByLabel('Sort by')).toHaveValue('updated');
  await expect(rows.nth(0)).toContainText('Milk soup');

  await updateRecipeViaApi(page, apple.id, {
    title: 'Apple pie',
    tagIds: [seasonTagId],
    ingredients: [{ ingredientId: tomatoId, quantity: '1', unit: 'piece' }],
    steps: [{ id: apple.steps[0].id, instruction: 'Bake well.' }],
    notes: 'Warm.',
  });
  await page.reload();
  await expect(page.getByLabel('Sort by')).toHaveValue('updated');
  await expect(rows.nth(0)).toContainText('Apple pie');
  await expect(rows.nth(1)).toContainText('Milk soup');
  await expect(rows.nth(2)).toContainText('Zucchini soup');

  await page.goto(`${state.spaUrl}/recipes?title=soup&tag=not-a-uuid&sort=bogus`);
  await expect(page.getByLabel('Filter by title')).toHaveValue('soup');
  await expect(page.getByLabel('Filter by tag')).toHaveValue('');
  await expect(page.getByLabel('Sort by')).toHaveValue('title');
  const validatedRows = page.getByRole('list', { name: 'Recipes' }).getByRole('listitem');
  await expect(validatedRows).toHaveCount(2);
  await expect(validatedRows.nth(0)).toContainText('Milk soup');
  await expect(validatedRows.nth(1)).toContainText('Zucchini soup');

  for (const id of [apple.id, zucchini.id, milk.id]) {
    await deleteRecipeStatusViaApi(page, id);
  }
  for (const name of ['Filter Course', 'Filter Season']) {
    await deleteTagThroughApi(page, name);
  }
});

test('recipe photos upload, preview, persist, replace, and remove through the real API', async ({
  page,
}) => {
  await openRecipes(page);
  await createIngredientViaApi(page, 'Photo Tomato');
  const redPng = Buffer.from(
    'iVBORw0KGgoAAAANSUhEUgAAAEAAAAAwCAYAAAChS3wfAAAAAXNSR0IArs4c6QAAAARnQU1BAACxjwv8YQUAAAAJcEhZcwAADsMAAA7DAcdvqGQAAABwSURBVGhD7dAhAQBADIDAtfsg3z/D5qkA4gyS2f/WbBhsGsBg0wAGmwYw2DSAwaYBDDYNYLBpAINNAxhsGsBg0wAGmwYw2DSAwaYBDDYNYLBpAINNAxhsGsBg0wAGmwYw2DSAwaYBDDYNYLBpAIPNAdqm4dLonc65AAAAAElFTkSuQmCC',
    'base64',
  );
  const bluePng = Buffer.from(
    'iVBORw0KGgoAAAANSUhEUgAAAEAAAAAwCAYAAAChS3wfAAAAAXNSR0IArs4c6QAAAARnQU1BAACxjwv8YQUAAAAJcEhZcwAADsMAAA7DAcdvqGQAAABwSURBVGhD7dAxAQAgEIDAT2cwM30/3akAwy2MzLn7zIbBpgEMNg1gsGkAg00DGGwawGDTAAabBjDYNIDBpgEMNg1gsGkAg00DGGwawGDTAAabBjDYNIDBpgEMNg1gsGkAg00DGGwawGDTAAabBjDYfGlKxbR+YpJTAAAAAElFTkSuQmCC',
    'base64',
  );

  await page.getByRole('link', { name: 'New recipe' }).click();
  const form = page.getByRole('form', { name: 'Create recipe' });
  await form.getByLabel('Title').fill('Photo pasta');
  const line1 = form.getByRole('group', { name: 'Ingredient line 1' });
  await line1.getByLabel('Ingredient').selectOption({ label: 'Photo Tomato' });
  await line1.getByLabel('Quantity').fill('250');
  await form.getByRole('group', { name: 'Step 1' }).getByLabel('Instruction').fill('Boil pasta.');
  await form.getByRole('button', { name: 'Add step' }).click();
  await form.getByRole('group', { name: 'Step 2' }).getByLabel('Instruction').fill('Add sauce.');

  await form
    .getByLabel('Cover photo')
    .setInputFiles({ name: 'cover-red.png', mimeType: 'image/png', buffer: redPng });
  const coverPreview = form.getByRole('img', { name: 'Cover photo preview' });
  await expect(coverPreview).toBeVisible();
  await expect.poll(() => coverPreview.evaluate((image) => image.naturalWidth)).toBeGreaterThan(0);
  await expect(coverPreview).toHaveAttribute('src', /^blob:/);

  const step1PhotoInput = form.getByRole('group', { name: 'Step 1' }).getByLabel('Step 1 photo');
  await step1PhotoInput.setInputFiles({ name: 'step-red.png', mimeType: 'image/png', buffer: redPng });
  const step1Preview = form.getByRole('img', { name: 'Step 1 photo preview' });
  await expect(step1Preview).toBeVisible();
  await expect.poll(() => step1Preview.evaluate((image) => image.naturalWidth)).toBeGreaterThan(0);
  await expect(form.getByRole('img', { name: 'Step 2 photo preview' })).toHaveCount(0);

  await form.getByRole('button', { name: 'Create recipe' }).click();
  await expect(page).toHaveURL(/\/recipes\/[0-9a-f-]{36}$/);
  await expect(page.getByRole('heading', { name: 'Photo pasta' })).toBeVisible();
  const recipeId = new URL(page.url()).pathname.split('/').pop() ?? '';

  const detailCover = page.getByRole('img', { name: 'Photo pasta cover photo' });
  await expect(detailCover).toBeVisible();
  await expect.poll(() => detailCover.evaluate((image) => image.naturalWidth)).toBeGreaterThan(0);
  const detailStepPhoto = page.getByRole('img', { name: 'Step 1 photo' });
  await expect(detailStepPhoto).toBeVisible();
  await expect.poll(() => detailStepPhoto.evaluate((image) => image.naturalWidth)).toBeGreaterThan(0);
  await expect(page.getByRole('img', { name: 'Step 2 photo' })).toHaveCount(0);

  const created = await getRecipeViaApi(page, recipeId);
  expect(created.coverPhotoId).toMatch(/^[0-9a-f-]{36}$/);
  expect(created.coverPhotoUrl).toBe(`/api/recipes/${recipeId}/cover`);
  expect(created.steps[0].photoId).toMatch(/^[0-9a-f-]{36}$/);
  expect(created.steps[0].photoUrl).toBe(
    `/api/recipes/${recipeId}/steps/${created.steps[0].id}/photo`,
  );
  expect(created.steps[1].photoId).toBeUndefined();
  expect(created.steps[1].photoUrl).toBeUndefined();

  const originalStepPhotoUrl = created.steps[0].photoUrl ?? '';
  const authenticatedPhoto = await page.evaluate(
    async ({ apiUrl, photoUrl }) => {
      const response = await fetch(`${apiUrl}${photoUrl}`, { credentials: 'include' });
      return { status: response.status, contentType: response.headers.get('content-type') };
    },
    { apiUrl: state.apiUrl, photoUrl: created.coverPhotoUrl ?? '' },
  );
  expect(authenticatedPhoto).toEqual({ status: 200, contentType: 'image/webp' });

  await page.getByRole('link', { name: 'Edit' }).click();
  await expect(page).toHaveURL(`${state.spaUrl}/recipes/${recipeId}/edit`);
  const editForm = page.getByRole('form', { name: 'Edit Photo pasta' });
  const existingCoverPreview = editForm.getByRole('img', { name: 'Cover photo preview' });
  await expect(existingCoverPreview).toBeVisible();
  await expect
    .poll(() => existingCoverPreview.evaluate((image) => image.naturalWidth))
    .toBeGreaterThan(0);
  const existingStepPreview = editForm.getByRole('img', { name: 'Step 1 photo preview' });
  await expect(existingStepPreview).toBeVisible();
  await expect
    .poll(() => existingStepPreview.evaluate((image) => image.naturalWidth))
    .toBeGreaterThan(0);

  await editForm
    .getByLabel('Cover photo')
    .setInputFiles({ name: 'cover-blue.png', mimeType: 'image/png', buffer: bluePng });
  await expect(existingCoverPreview).toHaveAttribute('src', /^blob:/);
  await editForm.getByRole('button', { name: 'Remove step 1 photo' }).click();
  await expect(editForm.getByRole('img', { name: 'Step 1 photo preview' })).toHaveCount(0);
  await editForm.getByRole('button', { name: 'Save recipe' }).click();
  await expect(page).toHaveURL(`${state.spaUrl}/recipes/${recipeId}`);
  await expect(page.getByRole('heading', { name: 'Photo pasta' })).toBeVisible();

  const replaced = await getRecipeViaApi(page, recipeId);
  expect(replaced.coverPhotoId).toMatch(/^[0-9a-f-]{36}$/);
  expect(replaced.coverPhotoId).not.toBe(created.coverPhotoId);
  expect(replaced.steps[0].photoId).toBeUndefined();
  expect(replaced.steps[0].photoUrl).toBeUndefined();
  await expect(page.getByRole('img', { name: 'Photo pasta cover photo' })).toBeVisible();
  await expect(page.getByRole('img', { name: 'Step 1 photo' })).toHaveCount(0);

  await page.getByRole('link', { name: 'Back to recipes' }).click();
  await expect(page).toHaveURL(`${state.spaUrl}/recipes`);
  const listCover = page
    .getByRole('list', { name: 'Recipes' })
    .locator('li')
    .filter({ hasText: 'Photo pasta' })
    .locator('img');
  await expect(listCover).toBeVisible();
  await expect.poll(() => listCover.evaluate((image) => image.naturalWidth)).toBeGreaterThan(0);
  await page.getByRole('list', { name: 'Recipes' }).getByRole('link', { name: 'Photo pasta' }).click();
  await expect(page).toHaveURL(`${state.spaUrl}/recipes/${recipeId}`);

  const removedPhotoStatus = await page.evaluate(
    async ({ apiUrl, photoUrl }) => {
      const response = await fetch(`${apiUrl}${photoUrl}`, { credentials: 'include' });
      return response.status;
    },
    { apiUrl: state.apiUrl, photoUrl: originalStepPhotoUrl },
  );
  expect(removedPhotoStatus).toBe(404);

  await page.getByRole('link', { name: 'Edit' }).click();
  const secondEditForm = page.getByRole('form', { name: 'Edit Photo pasta' });
  await secondEditForm.getByRole('button', { name: 'Remove cover photo' }).click();
  await expect(secondEditForm.getByRole('img', { name: 'Cover photo preview' })).toHaveCount(0);
  await secondEditForm.getByRole('button', { name: 'Save recipe' }).click();
  await expect(page).toHaveURL(`${state.spaUrl}/recipes/${recipeId}`);

  const removedCover = await getRecipeViaApi(page, recipeId);
  expect(removedCover.coverPhotoId).toBeUndefined();
  expect(removedCover.coverPhotoUrl).toBeUndefined();
  await expect(page.getByRole('img', { name: 'Photo pasta cover photo' })).toHaveCount(0);

  await deleteRecipeStatusViaApi(page, recipeId);
});

test('recipe form attaches 415 and 413 photo errors inline', async ({ page }) => {
  await openRecipes(page);
  await createIngredientViaApi(page, 'Photo Error Tomato');
  const invalidGif = Buffer.from('GIF89a-not-really-a-gif', 'ascii');
  const oversizedPng = Buffer.alloc(10 * 1024 * 1024 + 1, 1);

  await page.getByRole('link', { name: 'New recipe' }).click();
  const form = page.getByRole('form', { name: 'Create recipe' });
  await form.getByLabel('Title').fill('Broken photo recipe');
  const line1 = form.getByRole('group', { name: 'Ingredient line 1' });
  await line1.getByLabel('Ingredient').selectOption({ label: 'Photo Error Tomato' });
  await line1.getByLabel('Quantity').fill('100');
  await form.getByRole('group', { name: 'Step 1' }).getByLabel('Instruction').fill('Cook.');

  await form
    .getByLabel('Cover photo')
    .setInputFiles({ name: 'cover.gif', mimeType: 'image/gif', buffer: invalidGif });
  await form.getByRole('group', { name: 'Step 1' }).getByLabel('Step 1 photo').setInputFiles({
    name: 'huge.png',
    mimeType: 'image/png',
    buffer: oversizedPng,
  });
  await form.getByRole('button', { name: 'Create recipe' }).click();
  await expect(form.getByText('Photo must be a JPEG, PNG, or WebP image.')).toBeVisible();
  await expect(form.getByLabel('Cover photo')).toHaveAttribute('aria-invalid', 'true');
  await expect(page).toHaveURL(`${state.spaUrl}/recipes/new`);

  await form.getByRole('button', { name: 'Remove cover photo' }).click();
  await form.getByRole('button', { name: 'Create recipe' }).click();
  await expect(form.getByText('Photo exceeds the 10 MB upload limit.')).toBeVisible();
  await expect(
    form.getByRole('group', { name: 'Step 1' }).getByLabel('Step 1 photo'),
  ).toHaveAttribute('aria-invalid', 'true');
  await expect(page).toHaveURL(`${state.spaUrl}/recipes/new`);
});

test('recipe form maps server validation errors inline', async ({ page }) => {
  await openRecipes(page);
  await createIngredientViaApi(page, 'Validation Tomato');

  await page.getByRole('link', { name: 'New recipe' }).click();
  const form = page.getByRole('form', { name: 'Create recipe' });
  await form.getByLabel('Title').fill('Validation soup');
  const line1 = form.getByRole('group', { name: 'Ingredient line 1' });
  await line1.getByLabel('Ingredient').selectOption({ label: 'Validation Tomato' });
  await line1.getByLabel('Quantity').fill('100');
  await form.getByRole('group', { name: 'Step 1' }).getByLabel('Instruction').fill('Cook.');

  await page.route('**/api/recipes', async (route) => {
    if (route.request().method() !== 'POST') {
      await route.continue();
      return;
    }
    await route.fulfill({
      status: 400,
      contentType: 'application/problem+json',
      body: JSON.stringify({
        title: 'Validation failed',
        status: 400,
        errors: {
          title: ['Server says title is invalid.'],
          'ingredients[0].quantity': ['Server says quantity is invalid.'],
          'steps[0].instruction': ['Server says instruction is invalid.'],
          '$.rating': ['Server says rating is malformed.'],
        },
      }),
    });
  });

  await form.getByRole('button', { name: 'Create recipe' }).click();
  await expect(form.getByText('Server says title is invalid.')).toBeVisible();
  await expect(form.getByText('Server says quantity is invalid.')).toBeVisible();
  await expect(form.getByText('Server says instruction is invalid.')).toBeVisible();
  await expect(form.getByText('Server says rating is malformed.')).toBeVisible();
  await expect(page).toHaveURL(`${state.spaUrl}/recipes/new`);
  await page.unroute('**/api/recipes');
});
