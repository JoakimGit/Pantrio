import { useQueryClient, useSuspenseQuery } from '@tanstack/react-query';
import { getRouteApi, useNavigate } from '@tanstack/react-router';
import { ingredientsQueryOptions } from '@/api/ingredients';
import {
  recipeQueryKey,
  recipeQueryOptions,
  recipesQueryKey,
  updateRecipe,
} from '@/api/recipes';
import { tagsQueryOptions } from '@/api/tags';
import { Card, CardContent } from '@/components/ui/card';
import { RecipeForm } from './RecipeForm';
import { recipeFormValuesFromRecipe } from './recipeValidation';

const editRoute = getRouteApi('/_app/recipes/$recipeId/edit');

export function RecipeEditPage() {
  const { recipeId } = editRoute.useParams();
  const { data: recipe } = useSuspenseQuery(recipeQueryOptions(recipeId));
  const { data: ingredients } = useSuspenseQuery(ingredientsQueryOptions);
  const { data: tags } = useSuspenseQuery(tagsQueryOptions);
  const navigate = useNavigate();
  const queryClient = useQueryClient();

  return (
    <section aria-labelledby="edit-recipe-title" className="grid gap-6">
      <header>
        <p className="text-xs font-bold uppercase tracking-[0.12em] text-primary">Recipes</p>
        <h1
          id="edit-recipe-title"
          className="mt-2 font-heading text-[clamp(1.9rem,4vw,2.5rem)] leading-tight font-semibold tracking-[-0.015em]"
        >
          Edit {recipe.title}
        </h1>
        <p className="mt-3 max-w-[640px] text-base text-muted-foreground">
          Update the recipe details, tags, ingredient lines, and ordered steps.
        </p>
      </header>

      <Card className="gap-0 rounded-3xl border border-border py-7 shadow-[0_24px_60px_rgba(34,48,42,0.12)] ring-0">
        <CardContent className="px-7">
          <RecipeForm
            formLabel={`Edit ${recipe.title}`}
            initialValues={recipeFormValuesFromRecipe(recipe)}
            ingredients={ingredients}
            tags={tags}
            submitLabel="Save recipe"
            busySubmitLabel="Saving…"
            isUpdate
            onSubmit={async (input, media) => {
              const updated = await updateRecipe({ id: recipe.id, input, media });
              queryClient.setQueryData(recipeQueryKey(recipe.id), updated);
              await queryClient.invalidateQueries({ queryKey: recipesQueryKey });
              return updated;
            }}
            onSuccess={(updated) => {
              void navigate({
                to: '/recipes/$recipeId',
                params: { recipeId: updated.id },
              });
            }}
            onCancel={() => {
              void navigate({
                to: '/recipes/$recipeId',
                params: { recipeId: recipe.id },
              });
            }}
          />
        </CardContent>
      </Card>
    </section>
  );
}
