import { queryOptions } from '@tanstack/react-query';
import { z } from 'zod';
import { apiRequest } from './client';
import { canonicalUnitSchema } from './inventory';
import { recipeSchema } from './recipes';

const shortfallSchema = z.object({
  quantity: z.string(),
  unit: canonicalUnitSchema,
});

const missingIngredientSchema = z.object({
  ingredientId: z.uuid(),
  ingredientName: z.string(),
  shortfalls: z.array(shortfallSchema),
});

const cookableRecipeSchema = z.object({
  recipe: recipeSchema,
  canCookNow: z.boolean(),
  missingIngredients: z.array(missingIngredientSchema),
});

const cookableRecipesSchema = z.array(cookableRecipeSchema);

export type Shortfall = z.infer<typeof shortfallSchema>;
export type MissingIngredient = z.infer<typeof missingIngredientSchema>;
export type CookableRecipe = z.infer<typeof cookableRecipeSchema>;

export const cookableQueryKey = ['cookable'] as const;

export async function getCookableRecipes() {
  return cookableRecipesSchema.parse(await apiRequest('/api/recipes/cookable'));
}

export const cookableQueryOptions = queryOptions({
  queryKey: cookableQueryKey,
  queryFn: getCookableRecipes,
});
