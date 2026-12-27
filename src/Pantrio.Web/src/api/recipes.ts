import { queryOptions } from '@tanstack/react-query';
import { z } from 'zod';
import { apiRequest } from './client';
import { canonicalUnitSchema, type SupportedUnit } from './inventory';
import { tagSchema } from './tags';

const recipeIngredientSchema = z.object({
  id: z.uuid(),
  position: z.number().int().positive(),
  ingredientId: z.uuid(),
  ingredientName: z.string(),
  quantity: z.string(),
  unit: canonicalUnitSchema,
  note: z.string().optional(),
});

const recipeStepSchema = z.object({
  id: z.uuid(),
  position: z.number().int().positive(),
  instruction: z.string(),
  photoId: z.uuid().optional(),
  photoUrl: z.string().optional(),
});

export const recipeSchema = z.object({
  id: z.uuid(),
  title: z.string(),
  rating: z.number().int().min(1).max(5).optional(),
  prepTimeMinutes: z.number().int().positive().optional(),
  cookTimeMinutes: z.number().int().positive().optional(),
  servings: z.number().int().positive().optional(),
  notes: z.string().optional(),
  tags: z.array(tagSchema),
  coverPhotoId: z.uuid().optional(),
  coverPhotoUrl: z.string().optional(),
  ingredients: z.array(recipeIngredientSchema),
  steps: z.array(recipeStepSchema),
  createdAt: z.string(),
  updatedAt: z.string(),
});

const recipesSchema = z.array(recipeSchema);

export type Recipe = z.infer<typeof recipeSchema>;
export type RecipeIngredient = z.infer<typeof recipeIngredientSchema>;
export type RecipeStep = z.infer<typeof recipeStepSchema>;

export interface RecipeIngredientInput {
  ingredientId: string;
  quantity: string;
  unit: SupportedUnit;
  note?: string;
}

export interface RecipeSectionBreakInput {
  sectionBreak: true;
}

export type RecipeIngredientLineInput = RecipeIngredientInput | RecipeSectionBreakInput;

export interface RecipeStepInput {
  id?: string;
  instruction: string;
  photoId?: string | null;
}

export interface RecipeInput {
  title: string;
  rating?: number;
  prepTimeMinutes?: number;
  cookTimeMinutes?: number;
  servings?: number;
  notes?: string;
  coverPhotoId?: string | null;
  tagIds: string[];
  ingredients: RecipeIngredientLineInput[];
  steps: RecipeStepInput[];
}

export interface RecipeMediaInput {
  coverPhoto?: File;
  stepPhotos: Readonly<Record<number, File>>;
}

function appendMedia(body: FormData, media: RecipeMediaInput | undefined) {
  if (media?.coverPhoto) {
    body.append('coverPhoto', media.coverPhoto, media.coverPhoto.name);
  }
  for (const [position, file] of Object.entries(media?.stepPhotos ?? {})) {
    body.append(`stepPhoto_${position}`, file, file.name);
  }
}

export const recipesQueryKey = ['recipes'] as const;

export function recipeQueryKey(id: string) {
  return ['recipes', id] as const;
}

export async function getRecipes() {
  return recipesSchema.parse(await apiRequest('/api/recipes'));
}

export const recipesQueryOptions = queryOptions({
  queryKey: recipesQueryKey,
  queryFn: getRecipes,
});

export async function getRecipe(id: string) {
  return recipeSchema.parse(await apiRequest(`/api/recipes/${id}`));
}

export function recipeQueryOptions(id: string) {
  return queryOptions({
    queryKey: recipeQueryKey(id),
    queryFn: () => getRecipe(id),
  });
}

export async function createRecipe(input: RecipeInput, media?: RecipeMediaInput) {
  const body = new FormData();
  body.append('recipe', JSON.stringify(input));
  appendMedia(body, media);
  return recipeSchema.parse(
    await apiRequest('/api/recipes', {
      method: 'POST',
      body,
    }),
  );
}

export async function updateRecipe({
  id,
  input,
  media,
}: {
  id: string;
  input: RecipeInput;
  media?: RecipeMediaInput;
}) {
  const hasNewFiles = Boolean(media?.coverPhoto) || Object.keys(media?.stepPhotos ?? {}).length > 0;
  if (!hasNewFiles) {
    return recipeSchema.parse(
      await apiRequest(`/api/recipes/${id}`, {
        method: 'PUT',
        body: input,
      }),
    );
  }

  const body = new FormData();
  body.append('recipe', JSON.stringify(input));
  appendMedia(body, media);
  return recipeSchema.parse(
    await apiRequest(`/api/recipes/${id}`, {
      method: 'PUT',
      body,
    }),
  );
}

export async function deleteRecipe({ id }: Pick<Recipe, 'id'>) {
  await apiRequest(`/api/recipes/${id}`, {
    method: 'DELETE',
  });
}
