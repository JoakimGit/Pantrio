import { z } from 'zod';

export const inventorySortValues = ['ingredient', 'expiration'] as const;

export type InventorySort = (typeof inventorySortValues)[number];

const inventorySearchSchema = z.object({
  ingredient: z.string().catch('').optional(),
  sort: z.enum(inventorySortValues).catch('ingredient').optional(),
});

export type InventorySearch = z.infer<typeof inventorySearchSchema>;

export function validateInventorySearch(search: Record<string, unknown>) {
  const result = inventorySearchSchema.safeParse(search);
  return result.success ? result.data : {};
}
