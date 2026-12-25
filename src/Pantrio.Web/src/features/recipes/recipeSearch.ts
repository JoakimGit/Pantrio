import { z } from 'zod';

export const recipeSortValues = ['title', 'updated'] as const;

export type RecipeSort = (typeof recipeSortValues)[number];

const recipeSearchSchema = z.object({
  title: z.string().catch('').optional(),
  tag: z.uuid().optional().catch(undefined),
  sort: z.enum(recipeSortValues).catch('title').optional(),
});

export type RecipeSearch = z.infer<typeof recipeSearchSchema>;

export function validateRecipeSearch(search: Record<string, unknown>) {
  const result = recipeSearchSchema.safeParse(search);
  return result.success ? result.data : {};
}
