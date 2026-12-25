import { createFileRoute } from '@tanstack/react-router';
import { ingredientsQueryOptions } from '@/api/ingredients';
import { tagsQueryOptions } from '@/api/tags';
import { RecipeCreatePage } from '@/features/recipes/RecipeCreatePage';

export const Route = createFileRoute('/_app/recipes/new')({
  loader: async ({ context }) => {
    await Promise.all([
      context.queryClient.ensureQueryData(ingredientsQueryOptions),
      context.queryClient.ensureQueryData(tagsQueryOptions),
    ]);
  },
  component: RecipeCreatePage,
});
