import { queryOptions } from '@tanstack/react-query';
import { z } from 'zod';
import { apiRequest, apiRequestWithStatus } from './client';

export const supportedUnits = [
  'g',
  'kg',
  'ml',
  'l',
  'tsp',
  'tbsp',
  'piece',
  'slice',
  'can',
  'package',
] as const;

export type SupportedUnit = (typeof supportedUnits)[number];

export const canonicalUnits = ['g', 'ml', 'piece', 'slice', 'can', 'package'] as const;

export const expirationKinds = ['useBy', 'bestBefore', 'unknown'] as const;

export type ExpirationKind = (typeof expirationKinds)[number];

export const canonicalUnitSchema = z.enum(canonicalUnits);
const expirationKindSchema = z.enum(expirationKinds);

const inventoryItemSchema = z.object({
  id: z.uuid(),
  ingredientId: z.uuid(),
  ingredientName: z.string(),
  quantity: z.string(),
  unit: canonicalUnitSchema,
  expirationDate: z.string().optional(),
  expirationKind: expirationKindSchema.optional(),
});

const inventorySchema = z.array(inventoryItemSchema);

export type InventoryItem = z.infer<typeof inventoryItemSchema>;

export interface InventoryItemInput {
  ingredientId: string;
  quantity: string;
  unit: SupportedUnit;
  expirationDate?: string;
  expirationKind?: ExpirationKind;
}

export interface InventoryMutationResult {
  item: InventoryItem;
  merged: boolean;
}

export const inventoryQueryKey = ['inventory'] as const;

export async function getInventory() {
  return inventorySchema.parse(await apiRequest('/api/inventory'));
}

export const inventoryQueryOptions = queryOptions({
  queryKey: inventoryQueryKey,
  queryFn: getInventory,
});

export async function createInventoryItem(input: InventoryItemInput): Promise<InventoryMutationResult> {
  const response = await apiRequestWithStatus('/api/inventory', {
    method: 'POST',
    body: input,
  });
  return {
    item: inventoryItemSchema.parse(response.data),
    merged: response.status === 200,
  };
}

export async function updateInventoryItem({
  id,
  input,
}: {
  id: string;
  input: InventoryItemInput;
}): Promise<InventoryMutationResult> {
  const response = await apiRequestWithStatus(`/api/inventory/${id}`, {
    method: 'PUT',
    body: input,
  });
  const item = inventoryItemSchema.parse(response.data);
  return {
    item,
    merged: item.id !== id,
  };
}

export async function deleteInventoryItem({ id }: Pick<InventoryItem, 'id'>) {
  await apiRequest(`/api/inventory/${id}`, {
    method: 'DELETE',
  });
}
