import { createFileRoute } from '@tanstack/react-router';
import { ingredientsQueryOptions } from '@/api/ingredients';
import { tagsQueryOptions } from '@/api/tags';
import { RecipeCreatePage } from '@/features/recipes/RecipeCreatePage';

export const Route = createFileRoute('/_app/recipes/new')({
  loader: async ({ context }) => {
    await Promise.all([
      context.queryClient.query({ ...ingredientsQueryOptions, staleTime: 'static' }),
      context.queryClient.query({ ...tagsQueryOptions, staleTime: 'static' }),
    ]);
  },
  component: RecipeCreatePage,
});
