import { createFileRoute } from '@tanstack/react-router';
import { ingredientsQueryOptions } from '@/api/ingredients';
import { inventoryQueryOptions } from '@/api/inventory';
import { InventoryPage } from '@/features/inventory/InventoryPage';
import { validateInventorySearch } from '@/features/inventory/inventorySearch';

export const Route = createFileRoute('/_app/inventory')({
  validateSearch: validateInventorySearch,
  loader: async ({ context }) => {
    await Promise.all([
      context.queryClient.ensureQueryData(inventoryQueryOptions),
      context.queryClient.ensureQueryData(ingredientsQueryOptions),
    ]);
  },
  component: InventoryPage,
});
