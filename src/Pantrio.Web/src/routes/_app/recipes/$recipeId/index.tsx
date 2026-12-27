import { createFileRoute } from '@tanstack/react-router';
import { recipeQueryOptions } from '@/api/recipes';
import { RecipeDetailPage } from '@/features/recipes/RecipeDetailPage';

export const Route = createFileRoute('/_app/recipes/$recipeId/')({
  loader: async ({ context, params }) => {
    await context.queryClient.query({
      ...recipeQueryOptions(params.recipeId),
      staleTime: 'static',
    });
  },
  component: RecipeDetailPage,
});
