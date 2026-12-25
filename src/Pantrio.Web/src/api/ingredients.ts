import { queryOptions } from '@tanstack/react-query';
import { z } from 'zod';
import { apiRequest } from './client';

const ingredientSchema = z.object({
  id: z.uuid(),
  name: z.string(),
  archived: z.boolean(),
});

const ingredientsSchema = z.array(ingredientSchema);

export type Ingredient = z.infer<typeof ingredientSchema>;

export const ingredientsQueryKey = ['ingredients'] as const;

export async function getIngredients() {
  return ingredientsSchema.parse(await apiRequest('/api/ingredients'));
}

export const ingredientsQueryOptions = queryOptions({
  queryKey: ingredientsQueryKey,
  queryFn: getIngredients,
});

export async function createIngredient({ name }: Pick<Ingredient, 'name'>) {
  return ingredientSchema.parse(
    await apiRequest('/api/ingredients', {
      method: 'POST',
      body: { name },
    }),
  );
}

export async function updateIngredient({ id, name }: Pick<Ingredient, 'id' | 'name'>) {
  return ingredientSchema.parse(
    await apiRequest(`/api/ingredients/${id}`, {
      method: 'PATCH',
      body: { name },
    }),
  );
}

export async function archiveIngredient({ id }: Pick<Ingredient, 'id'>) {
  return ingredientSchema.parse(
    await apiRequest(`/api/ingredients/${id}/archive`, {
      method: 'POST',
    }),
  );
}

export async function restoreIngredient({ id }: Pick<Ingredient, 'id'>) {
  return ingredientSchema.parse(
    await apiRequest(`/api/ingredients/${id}/restore`, {
      method: 'POST',
    }),
  );
}
