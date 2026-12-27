import { useSuspenseQuery } from '@tanstack/react-query';
import { Link } from '@tanstack/react-router';
import { cookableQueryOptions, type CookableRecipe, type Shortfall } from '@/api/cookable';
import { RatingStars } from '@/components/RatingStars';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { RecipeCover } from '@/features/recipes/RecipeCover';
import { RecipeTags } from '@/features/recipes/RecipeTags';
import { formatDisplayQuantity } from '@/lib/quantity';

function formatShortfalls(shortfalls: ReadonlyArray<Shortfall>) {
  return shortfalls
    .map((shortfall) => {
      const display = formatDisplayQuantity(shortfall.quantity, shortfall.unit);
      return `${display.quantity} ${display.unit}`;
    })
    .join(', ');
}

function missingCountLabel(count: number) {
  return count === 1 ? '1 missing ingredient' : `${count} missing ingredients`;
}

function StatusBadges({ entry }: { entry: CookableRecipe }) {
  return (
    <>
      {entry.canCookNow ? (
        <span className="rounded-full bg-primary px-2.5 py-0.5 text-sm font-medium text-primary-foreground">
          Can cook now
        </span>
      ) : null}
      <span className="rounded-full bg-secondary px-2.5 py-0.5 text-sm font-medium text-secondary-foreground">
        {missingCountLabel(entry.missingIngredients.length)}
      </span>
    </>
  );
}

function MissingIngredients({ entry }: { entry: CookableRecipe }) {
  if (entry.canCookNow) {
    return null;
  }

  return (
    <ul
      aria-label={`Missing ingredients for ${entry.recipe.title}`}
      className="grid gap-1 text-sm text-muted-foreground"
    >
      {entry.missingIngredients.map((missing) => (
        <li key={missing.ingredientId}>
          <span className="font-medium text-foreground">{missing.ingredientName}</span>
          {': short by '}
          {formatShortfalls(missing.shortfalls)}
        </li>
      ))}
    </ul>
  );
}

export function CookablePage() {
  const { data: entries } = useSuspenseQuery(cookableQueryOptions);

  return (
    <section aria-labelledby="cookable-title" className="grid gap-6">
      <header>
        <p className="text-xs font-bold uppercase tracking-[0.12em] text-primary">Cookbook</p>
        <h1
          id="cookable-title"
          className="mt-2 font-heading text-[clamp(1.9rem,4vw,2.5rem)] leading-tight font-semibold tracking-[-0.015em]"
        >
          What can I cook
        </h1>
        <p className="mt-3 max-w-[640px] text-base text-muted-foreground">
          Every recipe ranked by how few missing ingredients it needs against your current inventory.
        </p>
      </header>

      <Card className="gap-0 rounded-3xl border border-border py-7 shadow-[0_24px_60px_rgba(34,48,42,0.12)] ring-0">
        <CardHeader className="gap-0 px-7">
          <CardTitle className="font-heading text-xl">Ranked recipes</CardTitle>
        </CardHeader>
        <CardContent className="px-7 pt-5">
          {entries.length === 0 ? (
            <p className="text-sm text-muted-foreground">
              No recipes to show yet. Add recipes or inventory items to see what you can cook.
            </p>
          ) : (
            <ol aria-label="Cookable recipes" className="divide-y divide-border">
              {entries.map((entry) => (
                <li
                  key={entry.recipe.id}
                  className="grid gap-4 py-5 first:pt-0 last:pb-0 sm:grid-cols-[minmax(0,1fr)_minmax(240px,320px)] sm:items-start sm:gap-8"
                >
                  <div className="flex min-w-0 items-start gap-4 sm:gap-5">
                    <Link
                      to="/recipes/$recipeId"
                      params={{ recipeId: entry.recipe.id }}
                      className="shrink-0"
                      tabIndex={-1}
                      aria-hidden="true"
                    >
                      <RecipeCover
                        coverPhotoUrl={entry.recipe.coverPhotoUrl}
                        className="h-20 w-28 rounded-xl border border-border sm:h-24 sm:w-36"
                      />
                    </Link>
                    <div className="grid min-w-0 content-start gap-2">
                      <h3 className="font-heading text-lg leading-snug font-semibold">
                        <Link
                          to="/recipes/$recipeId"
                          params={{ recipeId: entry.recipe.id }}
                          className="underline-offset-4 hover:underline"
                        >
                          {entry.recipe.title}
                        </Link>
                      </h3>
                      {entry.recipe.rating !== undefined ? (
                        <RatingStars rating={entry.recipe.rating} />
                      ) : null}
                      <RecipeTags tags={entry.recipe.tags} title={entry.recipe.title} />
                    </div>
                  </div>
                  <div className="grid content-start gap-2 sm:border-l sm:border-border sm:pl-6">
                    <div className="flex flex-wrap items-center gap-2">
                      <StatusBadges entry={entry} />
                    </div>
                    <MissingIngredients entry={entry} />
                  </div>
                </li>
              ))}
            </ol>
          )}
        </CardContent>
      </Card>
    </section>
  );
}
