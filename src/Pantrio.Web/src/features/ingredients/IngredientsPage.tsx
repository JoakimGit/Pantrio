import { useMemo } from 'react';
import { useSuspenseQuery } from '@tanstack/react-query';
import { ingredientsQueryOptions } from '@/api/ingredients';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { IngredientCreateForm } from './IngredientCreateForm';
import { IngredientRow } from './IngredientRow';

export function IngredientsPage() {
  const { data: ingredients } = useSuspenseQuery(ingredientsQueryOptions);
  const sortedIngredients = useMemo(() =>
    [...ingredients].sort((left, right) =>
      left.name.localeCompare(right.name, undefined, { sensitivity: 'base' }),
    ),
    [ingredients],
  );

  return (
    <section aria-labelledby="ingredients-title" className="grid gap-6">
      <header>
        <p className="text-xs font-bold uppercase tracking-[0.12em] text-primary">Catalog</p>
        <h1
          id="ingredients-title"
          className="mt-2 font-heading text-[clamp(1.9rem,4vw,2.5rem)] leading-tight font-semibold tracking-[-0.015em]"
        >
          Ingredients
        </h1>
        <p className="mt-3 max-w-[640px] text-base text-muted-foreground">
          Curate the ingredient catalog shared by recipes and inventory. Names are compared without regard to
          letter case, and archived ingredients stay hidden from new selections.
        </p>
      </header>

      <Card className="gap-0 rounded-3xl border border-border py-7 shadow-[0_24px_60px_rgba(34,48,42,0.12)] ring-0">
        <CardHeader className="gap-0 px-7">
          <CardTitle className="font-heading text-xl">Add an ingredient</CardTitle>
          <CardDescription className="mt-1">
            Names are trimmed and compared without regard to letter case, and must be unique across the catalog.
          </CardDescription>
        </CardHeader>
        <CardContent className="px-7 pt-5">
          <IngredientCreateForm ingredients={ingredients} />
        </CardContent>
      </Card>

      <Card className="gap-0 rounded-3xl border border-border py-7 shadow-[0_24px_60px_rgba(34,48,42,0.12)] ring-0">
        <CardHeader className="gap-0 px-7">
          <CardTitle className="font-heading text-xl">Your ingredients</CardTitle>
        </CardHeader>
        <CardContent className="px-7 pt-5">
          {sortedIngredients.length === 0 ? (
            <p className="text-sm text-muted-foreground">
              No ingredients yet. Add one above to start building your catalog.
            </p>
          ) : (
            <ul aria-label="Ingredients" className="divide-y divide-border">
              {sortedIngredients.map((ingredient) => (
                <IngredientRow key={ingredient.id} ingredient={ingredient} ingredients={ingredients} />
              ))}
            </ul>
          )}
        </CardContent>
      </Card>
    </section>
  );
}
