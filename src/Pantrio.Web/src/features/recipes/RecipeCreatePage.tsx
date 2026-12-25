import { useQueryClient, useSuspenseQuery } from '@tanstack/react-query';
import { useNavigate } from '@tanstack/react-router';
import { ingredientsQueryOptions } from '@/api/ingredients';
import { createRecipe, recipesQueryKey } from '@/api/recipes';
import { tagsQueryOptions } from '@/api/tags';
import { Card, CardContent } from '@/components/ui/card';
import { RecipeForm } from './RecipeForm';
import { emptyRecipeFormValues } from './recipeValidation';

export function RecipeCreatePage() {
  const { data: ingredients } = useSuspenseQuery(ingredientsQueryOptions);
  const { data: tags } = useSuspenseQuery(tagsQueryOptions);
  const navigate = useNavigate();
  const queryClient = useQueryClient();

  return (
    <section aria-labelledby="new-recipe-title" className="grid gap-6">
      <header>
        <p className="text-xs font-bold uppercase tracking-[0.12em] text-primary">Recipes</p>
        <h1
          id="new-recipe-title"
          className="mt-2 font-heading text-[clamp(1.9rem,4vw,2.5rem)] leading-tight font-semibold tracking-[-0.015em]"
        >
          New recipe
        </h1>
        <p className="mt-3 max-w-[640px] text-base text-muted-foreground">
          Add the title, details, tags, ingredient lines, and ordered steps for your dish.
        </p>
      </header>

      <Card className="gap-0 rounded-3xl border border-border py-7 shadow-[0_24px_60px_rgba(34,48,42,0.12)] ring-0">
        <CardContent className="px-7">
          <RecipeForm
            formLabel="Create recipe"
            initialValues={emptyRecipeFormValues()}
            ingredients={ingredients}
            tags={tags}
            submitLabel="Create recipe"
            busySubmitLabel="Saving…"
            onSubmit={async (input, media) => {
              const recipe = await createRecipe(input, media);
              await queryClient.invalidateQueries({ queryKey: recipesQueryKey });
              return recipe;
            }}
            onSuccess={(recipe) => {
              void navigate({
                to: '/recipes/$recipeId',
                params: { recipeId: recipe.id },
              });
            }}
            onCancel={() => {
              void navigate({ to: '/recipes' });
            }}
          />
        </CardContent>
      </Card>
    </section>
  );
}
