import { createFileRoute } from '@tanstack/react-router';
import { ingredientsQueryOptions } from '@/api/ingredients';
import { IngredientsPage } from '@/features/ingredients/IngredientsPage';

export const Route = createFileRoute('/_app/ingredients')({
  loader: async ({ context }) => {
    await context.queryClient.query({ ...ingredientsQueryOptions, staleTime: 'static' });
  },
  component: IngredientsPage,
});
