import { createFileRoute } from '@tanstack/react-router';
import { recipesQueryOptions } from '@/api/recipes';
import { tagsQueryOptions } from '@/api/tags';
import { RecipesPage } from '@/features/recipes/RecipesPage';
import { validateRecipeSearch } from '@/features/recipes/recipeSearch';

export const Route = createFileRoute('/_app/recipes/')({
  validateSearch: validateRecipeSearch,
  loader: async ({ context }) => {
    await Promise.all([
      context.queryClient.query({ ...recipesQueryOptions, staleTime: 'static' }),
      context.queryClient.query({ ...tagsQueryOptions, staleTime: 'static' }),
    ]);
  },
  component: RecipesPage,
});
