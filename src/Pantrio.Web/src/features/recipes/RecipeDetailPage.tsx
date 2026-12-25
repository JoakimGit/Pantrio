import { useState, type ReactNode } from 'react';
import { useMutation, useQueryClient, useSuspenseQuery } from '@tanstack/react-query';
import { getRouteApi, Link, useNavigate } from '@tanstack/react-router';
import { ArrowLeftIcon } from 'lucide-react';
import { resolveApiUrl } from '@/api/client';
import { deleteRecipe, recipeQueryOptions, recipesQueryKey } from '@/api/recipes';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { Card, CardContent } from '@/components/ui/card';
import { formatDisplayQuantity } from '@/lib/quantity';

const detailRoute = getRouteApi('/_app/recipes/$recipeId/');

export function RecipeDetailPage() {
  const { recipeId } = detailRoute.useParams();
  const { data: recipe } = useSuspenseQuery(recipeQueryOptions(recipeId));
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const [confirmingDelete, setConfirmingDelete] = useState(false);
  const deleteMutation = useMutation({ mutationFn: deleteRecipe });

  const ingredientItems: ReactNode[] = [];
  let previousPosition = 0;
  for (const line of recipe.ingredients) {
    const gaps = line.position - previousPosition - 1;
    for (let gap = 0; gap < gaps; gap += 1) {
      ingredientItems.push(<li key={`${line.id}-empty-${gap}`} role="separator" className="h-2" />);
    }
    const displayQuantity = formatDisplayQuantity(line.quantity, line.unit);
    ingredientItems.push(
      <li key={line.id} className="flex flex-wrap items-baseline gap-2 text-base text-foreground">
        <span className="font-medium">
          {displayQuantity.quantity} {displayQuantity.unit}
        </span>
        <span>{line.ingredientName}</span>
        {line.note ? <span className="text-muted-foreground">({line.note})</span> : null}
      </li>,
    );
    previousPosition = line.position;
  }

  return (
    <section aria-labelledby="recipe-title" className="grid gap-6">
      <header className="grid gap-3">
        <div>
          <Link
            to="/recipes"
            className="inline-flex w-fit items-center gap-1.5 text-sm font-medium text-muted-foreground transition-colors hover:text-foreground"
          >
            <ArrowLeftIcon className="size-4" />
            Back to recipes
          </Link>
        </div>
        <div>
          <p className="text-xs font-bold uppercase tracking-[0.12em] text-primary">Recipe</p>
          <h1
            id="recipe-title"
            className="mt-2 font-heading text-[clamp(1.9rem,4vw,2.5rem)] leading-tight font-semibold tracking-[-0.015em]"
          >
            {recipe.title}
          </h1>
        </div>
        <div className="flex flex-wrap items-center gap-2">
          <Button asChild variant="outline" className="h-10 rounded-xl px-4">
            <Link to="/recipes/$recipeId/edit" params={{ recipeId: recipe.id }}>
              Edit
            </Link>
          </Button>
          <Button
            type="button"
            variant="destructive"
            className="h-10 rounded-xl px-4"
            onClick={() => {
              setConfirmingDelete(true);
            }}
          >
            Delete
          </Button>
        </div>
      </header>

      {confirmingDelete ? (
        <div className="flex flex-col gap-3 rounded-2xl border border-destructive/25 bg-destructive/5 p-4 sm:flex-row sm:items-center sm:justify-between">
          <p className="text-sm text-foreground">
            Delete recipe &quot;{recipe.title}&quot;? This cannot be undone.
          </p>
          <div className="flex items-center gap-2">
            <Button
              type="button"
              variant="destructive"
              disabled={deleteMutation.isPending}
              onClick={() => {
                deleteMutation.mutate(
                  { id: recipe.id },
                  {
                    onSuccess: async () => {
                      await queryClient.invalidateQueries({ queryKey: recipesQueryKey });
                      await navigate({ to: '/recipes' });
                    },
                  },
                );
              }}
            >
              {deleteMutation.isPending ? 'Deleting…' : 'Confirm delete'}
            </Button>
            <Button
              type="button"
              variant="outline"
              disabled={deleteMutation.isPending}
              onClick={() => {
                setConfirmingDelete(false);
              }}
            >
              Cancel
            </Button>
          </div>
          {deleteMutation.isError ? (
            <Alert variant="destructive" className="rounded-xl border-destructive/25 bg-destructive/5">
              <AlertDescription className="text-destructive">
                Could not delete recipe. Check your connection and try again.
              </AlertDescription>
            </Alert>
          ) : null}
        </div>
      ) : null}

      <Card className="gap-0 rounded-3xl border border-border py-7 shadow-[0_24px_60px_rgba(34,48,42,0.12)] ring-0">
        <CardContent className="grid gap-6 px-7">
          {recipe.coverPhotoUrl ? (
            <img
              src={resolveApiUrl(recipe.coverPhotoUrl)}
              alt={`${recipe.title} cover photo`}
              className="aspect-video w-full rounded-2xl border border-border bg-muted/30 object-cover"
            />
          ) : null}
          <div className="grid content-start gap-6 lg:grid-cols-[2fr_3fr]">
            <div className="grid content-start gap-6">
              <section aria-labelledby="recipe-details-heading" className="grid gap-2">
                <h2 id="recipe-details-heading" className="font-heading text-lg font-semibold">
                  Details
                </h2>
                <ul aria-label="Recipe details" className="grid gap-1 text-base text-muted-foreground">
                  {recipe.rating !== undefined ? <li>Rating: {recipe.rating}/5</li> : null}
                  {recipe.prepTimeMinutes !== undefined ? (
                    <li>Prep time: {recipe.prepTimeMinutes} minutes</li>
                  ) : null}
                  {recipe.cookTimeMinutes !== undefined ? (
                    <li>Cook time: {recipe.cookTimeMinutes} minutes</li>
                  ) : null}
                  {recipe.servings !== undefined ? <li>Servings: {recipe.servings}</li> : null}
                  {recipe.rating === undefined &&
                    recipe.prepTimeMinutes === undefined &&
                    recipe.cookTimeMinutes === undefined &&
                    recipe.servings === undefined ? (
                    <li>No rating, times, or servings recorded.</li>
                  ) : null}
                </ul>
                {recipe.tags.length > 0 ? (
                  <ul aria-label="Recipe tags" className="flex flex-wrap gap-1.5">
                    {recipe.tags.map((tag) => (
                      <li
                        key={tag.id}
                        className="rounded-full bg-secondary px-2.5 py-0.5 text-sm font-medium text-secondary-foreground"
                      >
                        {tag.name}
                      </li>
                    ))}
                  </ul>
                ) : null}
              </section>

              {recipe.notes ? (
                <section aria-labelledby="recipe-notes-heading" className="grid gap-2">
                  <h2 id="recipe-notes-heading" className="font-heading text-lg font-semibold">
                    Notes
                  </h2>
                  <p className="whitespace-pre-line text-base text-foreground">{recipe.notes}</p>
                </section>
              ) : null}

              <section aria-labelledby="recipe-ingredients-heading" className="grid gap-2">
                <h2 id="recipe-ingredients-heading" className="font-heading text-lg font-semibold">
                  Ingredients
                </h2>
                <ul aria-label="Recipe ingredients" className="grid gap-2">
                  {ingredientItems}
                </ul>
              </section>
            </div>

            <section aria-labelledby="recipe-steps-heading" className="grid content-start gap-2">
              <h2 id="recipe-steps-heading" className="font-heading text-lg font-semibold">
                Steps
              </h2>
              <ol aria-label="Recipe steps" className="grid list-decimal gap-3 pl-5 text-base text-foreground">
                {recipe.steps.map((step) => (
                  <li key={step.id}>
                    <div className='grid gap-2'>
                      <span>{step.instruction}</span>
                      {step.photoUrl ? (
                        <img
                          src={resolveApiUrl(step.photoUrl)}
                          alt={`Step ${step.position} photo`}
                          className="h-44 w-full max-w-md rounded-2xl border border-border bg-muted/30 object-cover"
                        />
                      ) : null}
                    </div>
                  </li>
                ))}
              </ol>
            </section>
          </div>
        </CardContent>
      </Card>
    </section>
  );
}
