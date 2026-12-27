import { useMemo, useState } from 'react';
import { useSuspenseQuery } from '@tanstack/react-query';
import { getRouteApi, Link } from '@tanstack/react-router';
import { PlusIcon } from 'lucide-react';
import { recipesQueryOptions, type Recipe } from '@/api/recipes';
import { tagsQueryOptions } from '@/api/tags';
import { RatingStars } from '@/components/RatingStars';
import { Button } from '@/components/ui/button';
import { Card, CardAction, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { RecipeCover } from './RecipeCover';
import { RecipeTags } from './RecipeTags';
import type { RecipeSort } from './recipeSearch';

const selectClassName =
  'h-10 w-full rounded-xl border border-input bg-white px-3 text-base outline-none transition-colors focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/50';

const recipesRoute = getRouteApi('/_app/recipes/');

function compareTitles(left: Recipe, right: Recipe) {
  return left.title.localeCompare(right.title, undefined, { sensitivity: 'base' });
}

function compareUpdated(left: Recipe, right: Recipe) {
  return Date.parse(right.updatedAt) - Date.parse(left.updatedAt);
}

export function RecipesPage() {
  const { data: recipes } = useSuspenseQuery(recipesQueryOptions);
  const { data: tags } = useSuspenseQuery(tagsQueryOptions);
  const search = recipesRoute.useSearch();
  const navigate = recipesRoute.useNavigate();
  const searchTitle = search.title ?? '';
  const [titleInput, setTitleInput] = useState(searchTitle);
  const [syncedTitle, setSyncedTitle] = useState(searchTitle);
  if (searchTitle !== syncedTitle) {
    setSyncedTitle(searchTitle);
    setTitleInput(searchTitle);
  }

  const titleFilter = searchTitle.trim().toLowerCase();
  const tagFilter = search.tag ?? '';
  const sort = search.sort ?? 'title';
  const sortedTags = useMemo(
    () =>
      [...tags].sort((left, right) =>
        left.name.localeCompare(right.name, undefined, { sensitivity: 'base' }),
      ),
    [tags],
  );

  const visibleRecipes = useMemo(() => {
    let filtered = recipes;
    if (titleFilter) {
      filtered = filtered.filter((recipe) => recipe.title.toLowerCase().includes(titleFilter));
    }
    if (tagFilter) {
      filtered = filtered.filter((recipe) => recipe.tags.some((tag) => tag.id === tagFilter));
    }
    return [...filtered].sort((left, right) => {
      const primary = sort === 'updated' ? compareUpdated(left, right) : compareTitles(left, right);
      if (primary !== 0) {
        return primary;
      }
      const secondary =
        sort === 'updated' ? compareTitles(left, right) : compareUpdated(left, right);
      if (secondary !== 0) {
        return secondary;
      }
      return left.id.localeCompare(right.id);
    });
  }, [recipes, sort, tagFilter, titleFilter]);

  function updateTitle(value: string) {
    setTitleInput(value);
    navigate({
      search: (previous) => ({
        ...previous,
        title: value === '' ? undefined : value,
      }),
      replace: true,
    });
  }

  function updateTag(value: string) {
    navigate({
      search: (previous) => ({
        ...previous,
        tag: value === '' ? undefined : value,
      }),
      replace: true,
    });
  }

  function updateSort(value: RecipeSort) {
    navigate({
      search: (previous) => ({
        ...previous,
        sort: value === 'title' ? undefined : value,
      }),
      replace: true,
    });
  }

  return (
    <section aria-labelledby="recipes-title" className="grid gap-6">
      <header>
        <p className="text-xs font-bold uppercase tracking-[0.12em] text-primary">Cookbook</p>
        <h1
          id="recipes-title"
          className="mt-2 font-heading text-[clamp(1.9rem,4vw,2.5rem)] leading-tight font-semibold tracking-[-0.015em]"
        >
          Recipes
        </h1>
        <p className="mt-3 max-w-[640px] text-base text-muted-foreground">
          Keep your collection of dishes, their ingredients, and their steps in one place.
        </p>
      </header>

      <Card className="gap-0 rounded-3xl border border-border py-7 shadow-[0_24px_60px_rgba(34,48,42,0.12)] ring-0">
        <CardHeader className="gap-0 px-7">
          <CardTitle className="font-heading text-xl">Your recipes</CardTitle>
          <CardAction>
            <Button asChild className="h-10 rounded-xl px-4">
              <Link to="/recipes/new">
                <PlusIcon />
                New recipe
              </Link>
            </Button>
          </CardAction>
        </CardHeader>
        <CardContent className="grid gap-4 px-7 pt-5">
          <div className="grid gap-3 sm:grid-cols-[minmax(0,1fr)_minmax(0,1fr)_minmax(180px,auto)] sm:items-end">
            <div className="grid gap-2">
              <Label htmlFor="recipe-title-filter" className="text-sm font-semibold">
                Filter by title
              </Label>
              <Input
                id="recipe-title-filter"
                value={titleInput}
                placeholder="e.g. Soup"
                onChange={(event) => {
                  updateTitle(event.target.value);
                }}
                className="h-10 rounded-xl bg-white px-3.5 text-base"
              />
            </div>
            <div className="grid gap-2">
              <Label htmlFor="recipe-tag-filter" className="text-sm font-semibold">
                Filter by tag
              </Label>
              <select
                id="recipe-tag-filter"
                value={tagFilter}
                onChange={(event) => {
                  updateTag(event.target.value);
                }}
                className={selectClassName}
              >
                <option value="">All tags</option>
                {sortedTags.map((tag) => (
                  <option key={tag.id} value={tag.id}>
                    {tag.name}
                  </option>
                ))}
              </select>
            </div>
            <div className="grid gap-2">
              <Label htmlFor="recipe-sort" className="text-sm font-semibold">
                Sort by
              </Label>
              <select
                id="recipe-sort"
                value={sort}
                onChange={(event) => {
                  updateSort(event.target.value as RecipeSort);
                }}
                className={selectClassName}
              >
                <option value="title">Title</option>
                <option value="updated">Last updated</option>
              </select>
            </div>
          </div>

          {recipes.length === 0 ? (
            <p className="text-sm text-muted-foreground">
              No recipes yet. Add one to start your collection.
            </p>
          ) : visibleRecipes.length === 0 ? (
            <p className="text-sm text-muted-foreground">No recipes match this filter.</p>
          ) : (
            <ul aria-label="Recipes" className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
              {visibleRecipes.map((recipe) => (
                <li key={recipe.id} className="h-full">
                  <article className="flex h-full flex-col overflow-hidden rounded-2xl border border-border bg-background/50">
                    <Link
                      to="/recipes/$recipeId"
                      params={{ recipeId: recipe.id }}
                      className="block shrink-0 overflow-hidden"
                      tabIndex={-1}
                      aria-hidden="true"
                    >
                      <RecipeCover
                        coverPhotoUrl={recipe.coverPhotoUrl}
                        className="aspect-[4/3] w-full"
                      />
                    </Link>
                    <div className="flex flex-1 flex-col gap-2 p-4">
                      <h3 className="font-heading text-lg leading-snug font-semibold">
                        <Link
                          to="/recipes/$recipeId"
                          params={{ recipeId: recipe.id }}
                          className="underline-offset-4 hover:underline"
                        >
                          {recipe.title}
                        </Link>
                      </h3>
                      {recipe.rating !== undefined ? <RatingStars rating={recipe.rating} /> : null}
                      <RecipeTags tags={recipe.tags} title={recipe.title} />
                    </div>
                  </article>
                </li>
              ))}
            </ul>
          )}
        </CardContent>
      </Card>
    </section>
  );
}
