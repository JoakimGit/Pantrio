import { expect, test, type Page } from '@playwright/test';
import { readE2EState } from '../e2e-state';

const state = readE2EState();

async function signIn(page: Page) {
  await page.goto(`${state.spaUrl}/login`);
  await page.getByLabel('Password').fill(state.password);
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page).toHaveURL(`${state.spaUrl}/`);
}

async function openInventory(page: Page) {
  await signIn(page);
  await page.getByRole('link', { name: 'Inventory' }).click();
  await expect(page).toHaveURL(`${state.spaUrl}/inventory`);
  await expect(page.getByRole('heading', { name: 'Inventory' })).toBeVisible();
}

interface ApiInventoryItem {
  id: string;
  ingredientId: string;
  ingredientName: string;
  quantity: string;
  unit: string;
  expirationDate?: string;
  expirationKind?: string;
}

async function apiInventory(page: Page) {
  return (await page.evaluate(async (apiUrl) => {
    const response = await fetch(`${apiUrl}/api/inventory`, { credentials: 'include' });
    const payload: unknown = await response.json();
    if (!Array.isArray(payload)) {
      throw new Error('Expected the inventory response to be an array.');
    }
    return payload.map((item) => {
      if (
        typeof item !== 'object' ||
        item === null ||
        !('id' in item) ||
        typeof item.id !== 'string' ||
        !('ingredientName' in item) ||
        typeof item.ingredientName !== 'string' ||
        !('quantity' in item) ||
        typeof item.quantity !== 'string' ||
        !('unit' in item) ||
        typeof item.unit !== 'string'
      ) {
        throw new Error('Expected each inventory item to have id, ingredientName, quantity, and unit.');
      }
      return {
        id: item.id,
        ingredientId: 'ingredientId' in item && typeof item.ingredientId === 'string' ? item.ingredientId : '',
        ingredientName: item.ingredientName,
        quantity: item.quantity,
        unit: item.unit,
        expirationDate:
          'expirationDate' in item && typeof item.expirationDate === 'string'
            ? item.expirationDate
            : undefined,
        expirationKind:
          'expirationKind' in item && typeof item.expirationKind === 'string'
            ? item.expirationKind
            : undefined,
      };
    });
  }, state.apiUrl)) as ApiInventoryItem[];
}

function inventoryList(page: Page) {
  return page.getByRole('list', { name: 'Inventory' });
}

function inventoryRow(page: Page, ingredientName: string) {
  return inventoryList(page).getByRole('listitem').filter({ hasText: ingredientName });
}

async function createItemThroughModal(
  page: Page,
  {
    ingredientName,
    quantity,
    unit,
    expirationDate,
    expirationKind,
  }: {
    ingredientName: string;
    quantity: string;
    unit: string;
    expirationDate?: string;
    expirationKind?: string;
  },
) {
  await page.getByRole('button', { name: 'New inventory item' }).click();
  const dialog = page.getByRole('dialog', { name: 'Add an inventory item' });
  const form = dialog.getByRole('form', { name: 'Add inventory item' });
  await form.getByRole('button', { name: 'Create new ingredient' }).click();
  await form.getByLabel('New ingredient name').fill(ingredientName);
  await form.getByRole('button', { name: 'Create ingredient' }).click();
  await expect(form.getByLabel('Ingredient').locator('option:checked')).toHaveText(ingredientName);

  await form.getByLabel('Quantity').fill(quantity);
  await form.getByLabel('Unit').selectOption(unit);
  if (expirationDate) {
    await form.getByLabel('Expiration date').fill(expirationDate);
    await form.getByLabel('Expiration kind').selectOption(expirationKind ?? 'unknown');
  } else {
    await expect(form.getByLabel('Expiration kind')).toBeDisabled();
  }

  await form.getByRole('button', { name: 'Add item' }).click();
  await expect(dialog).toHaveCount(0);
  const row = inventoryRow(page, ingredientName);
  await expect(row).toBeVisible();
}

async function deleteRowThroughUi(page: Page, ingredientName: string) {
  const row = inventoryRow(page, ingredientName);
  await row.getByRole('button', { name: /^Delete / }).click();
  await expect(row).toContainText(`Remove ${ingredientName}`);
  await row.getByRole('button', { name: 'Confirm delete' }).click();
  await expect(row).toHaveCount(0);
}

test('owner can create an inventory item with a new ingredient, merge, edit, and delete items through the real API', async ({
  page,
}) => {
  await openInventory(page);

  await page.getByRole('button', { name: 'New inventory item' }).click();
  let createDialog = page.getByRole('dialog', { name: 'Add an inventory item' });
  let form = createDialog.getByRole('form', { name: 'Add inventory item' });
  await form.getByRole('button', { name: 'Create new ingredient' }).click();
  await form.getByLabel('New ingredient name').fill('Inventory Tomato');
  await form.getByRole('button', { name: 'Create ingredient' }).click();
  await expect(form.getByLabel('Ingredient').locator('option:checked')).toHaveText(
    'Inventory Tomato',
  );

  await expect(form.getByLabel('Expiration kind')).toBeDisabled();
  await form.getByLabel('Quantity').fill('500');
  await form.getByLabel('Unit').selectOption('g');
  await form.getByLabel('Expiration date').fill('2026-01-20');
  await expect(form.getByLabel('Expiration kind')).toBeEnabled();
  await expect(form.getByLabel('Expiration kind')).toHaveValue('unknown');
  await form.getByLabel('Expiration kind').selectOption('useBy');
  await form.getByRole('button', { name: 'Add item' }).click();
  await expect(createDialog).toHaveCount(0);

  const list = inventoryList(page);
  const row = inventoryRow(page, 'Inventory Tomato');
  await expect(row).toContainText('500 g');
  await expect(row).toContainText('Use by: 2026-01-20');
  await expect(page.getByRole('status')).toContainText('Added Inventory Tomato: 500 g.');
  await expect
    .poll(async () => (await apiInventory(page)).find((item) => item.ingredientName === 'Inventory Tomato'))
    .toEqual(
      expect.objectContaining({
        quantity: '500.000000',
        unit: 'g',
        expirationDate: '2026-01-20',
        expirationKind: 'useBy',
      }),
    );

  await page.getByRole('button', { name: 'New inventory item' }).click();
  createDialog = page.getByRole('dialog', { name: 'Add an inventory item' });
  form = createDialog.getByRole('form', { name: 'Add inventory item' });
  await expect(form.getByLabel('Quantity')).toHaveValue('');
  await form.getByLabel('Ingredient').selectOption({ label: 'Inventory Tomato' });
  await form.getByLabel('Quantity').fill('1');
  await form.getByLabel('Unit').selectOption('kg');
  await form.getByLabel('Expiration date').fill('2026-01-20');
  await form.getByLabel('Expiration kind').selectOption('useBy');
  await form.getByRole('button', { name: 'Add item' }).click();
  await expect(createDialog).toHaveCount(0);

  await expect(page.getByRole('status')).toContainText(
    'Merged with the existing Inventory Tomato item; quantity is now 1500 g.',
  );
  await expect(list.getByRole('listitem').filter({ hasText: 'Inventory Tomato' })).toHaveCount(1);
  await expect(row).toContainText('1500 g');
  await expect
    .poll(
      async () =>
        (await apiInventory(page)).filter((item) => item.ingredientName === 'Inventory Tomato'),
    )
    .toEqual([expect.objectContaining({ quantity: '1500.000000', unit: 'g' })]);

  await row.getByRole('button', { name: /^Edit Inventory Tomato/ }).click();
  const editDialog = page.getByRole('dialog', { name: 'Edit Inventory Tomato' });
  const editForm = editDialog.getByRole('form', { name: /^Edit Inventory Tomato/ });
  await expect(editForm.getByLabel('Quantity')).toHaveValue('1500');
  await expect(editForm.getByLabel('Unit')).toHaveValue('g');
  await expect(editForm.getByLabel('Expiration date')).toHaveValue('2026-01-20');
  await expect(editForm.getByLabel('Expiration kind')).toHaveValue('useBy');

  await editForm.getByLabel('Expiration date').fill('');
  await expect(editForm.getByLabel('Expiration kind')).toBeDisabled();
  await editForm.getByLabel('Quantity').fill('2');
  await editForm.getByLabel('Unit').selectOption('kg');
  await editForm.getByLabel('Expiration date').fill('2026-02-01');
  await expect(editForm.getByLabel('Expiration kind')).toBeEnabled();
  await expect(editForm.getByLabel('Expiration kind')).toHaveValue('unknown');
  await editForm.getByLabel('Expiration kind').selectOption('bestBefore');
  await editForm.getByRole('button', { name: 'Save' }).click();
  await expect(editDialog).toHaveCount(0);

  await expect(page.getByRole('status')).toContainText('Updated Inventory Tomato.');
  await expect(row).toContainText('2000 g');
  await expect(row).toContainText('Best before: 2026-02-01');
  await expect
    .poll(async () => (await apiInventory(page)).find((item) => item.ingredientName === 'Inventory Tomato'))
    .toEqual(
      expect.objectContaining({
        quantity: '2000.000000',
        unit: 'g',
        expirationDate: '2026-02-01',
        expirationKind: 'bestBefore',
      }),
    );

  await deleteRowThroughUi(page, 'Inventory Tomato');
  await expect(page.getByRole('status')).toContainText('Removed Inventory Tomato from inventory.');
  await expect
    .poll(
      async () =>
        (await apiInventory(page)).filter((item) => item.ingredientName === 'Inventory Tomato'),
    )
    .toEqual([]);
});

test('inventory filtering and sorting persist in validated URL search params through the real API', async ({
  page,
}) => {
  await openInventory(page);

  await createItemThroughModal(page, {
    ingredientName: 'Inventory Apples',
    quantity: '500',
    unit: 'g',
    expirationDate: '2026-03-10',
    expirationKind: 'bestBefore',
  });
  await createItemThroughModal(page, {
    ingredientName: 'Inventory Zucchini',
    quantity: '2.5',
    unit: 'piece',
    expirationDate: '2026-01-05',
    expirationKind: 'useBy',
  });
  await createItemThroughModal(page, {
    ingredientName: 'Inventory Milk',
    quantity: '1',
    unit: 'l',
  });

  const rows = inventoryList(page).getByRole('listitem');
  await expect(rows).toHaveCount(3);
  await expect(rows.nth(0)).toContainText('Inventory Apples');
  await expect(rows.nth(1)).toContainText('Inventory Milk');
  await expect(rows.nth(2)).toContainText('Inventory Zucchini');
  await expect(rows.nth(2)).toContainText('2.5 piece');
  await expect(rows.nth(1)).toContainText('1000 ml');

  const filterInput = page.getByLabel('Filter by ingredient');
  const sortSelect = page.getByLabel('Sort by');
  await expect(sortSelect).toHaveValue('ingredient');

  await filterInput.fill('milk');
  await expect.poll(() => new URL(page.url()).searchParams.get('ingredient')).toBe('milk');
  await expect(rows).toHaveCount(1);
  await expect(rows.nth(0)).toContainText('Inventory Milk');

  await page.reload();
  await expect(page.getByLabel('Filter by ingredient')).toHaveValue('milk');
  await expect(rows).toHaveCount(1);
  await expect(rows.nth(0)).toContainText('Inventory Milk');

  await page.getByLabel('Filter by ingredient').fill('');
  await expect.poll(() => new URL(page.url()).searchParams.get('ingredient')).toBeNull();
  await expect(rows).toHaveCount(3);

  await page.getByLabel('Sort by').selectOption('expiration');
  await expect.poll(() => new URL(page.url()).searchParams.get('sort')).toBe('expiration');
  await expect(rows.nth(0)).toContainText('Inventory Zucchini');
  await expect(rows.nth(1)).toContainText('Inventory Apples');
  await expect(rows.nth(2)).toContainText('Inventory Milk');

  await page.reload();
  await expect(page.getByLabel('Sort by')).toHaveValue('expiration');
  await expect(rows.nth(0)).toContainText('Inventory Zucchini');
  await expect(rows.nth(1)).toContainText('Inventory Apples');
  await expect(rows.nth(2)).toContainText('Inventory Milk');

  await page.getByLabel('Filter by ingredient').fill('inventory');
  await expect.poll(() => new URL(page.url()).searchParams.get('ingredient')).toBe('inventory');
  await expect.poll(() => new URL(page.url()).searchParams.get('sort')).toBe('expiration');
  await page.reload();
  await expect(page.getByLabel('Filter by ingredient')).toHaveValue('inventory');
  await expect(page.getByLabel('Sort by')).toHaveValue('expiration');
  await expect(rows).toHaveCount(3);

  await page.goto(`${state.spaUrl}/inventory?ingredient=inventory&sort=not-a-sort`);
  await expect(page.getByLabel('Filter by ingredient')).toHaveValue('inventory');
  await expect(page.getByLabel('Sort by')).toHaveValue('ingredient');
  await expect(rows.nth(0)).toContainText('Inventory Apples');
  await expect(rows.nth(1)).toContainText('Inventory Milk');
  await expect(rows.nth(2)).toContainText('Inventory Zucchini');

  await deleteRowThroughUi(page, 'Inventory Apples');
  await deleteRowThroughUi(page, 'Inventory Milk');
  await deleteRowThroughUi(page, 'Inventory Zucchini');
  await expect(page.getByText('No inventory items yet.')).toBeVisible();
});
