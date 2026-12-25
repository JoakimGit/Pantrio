import { createFileRoute } from '@tanstack/react-router';
import { ingredientsQueryOptions } from '@/api/ingredients';
import { recipeQueryOptions } from '@/api/recipes';
import { tagsQueryOptions } from '@/api/tags';
import { RecipeEditPage } from '@/features/recipes/RecipeEditPage';

export const Route = createFileRoute('/_app/recipes/$recipeId/edit')({
  loader: async ({ context, params }) => {
    await Promise.all([
      context.queryClient.ensureQueryData(recipeQueryOptions(params.recipeId)),
      context.queryClient.ensureQueryData(ingredientsQueryOptions),
      context.queryClient.ensureQueryData(tagsQueryOptions),
    ]);
  },
  component: RecipeEditPage,
});
