import { z } from 'zod';
import { ApiError } from '@/api/client';
import type { Ingredient } from '@/api/ingredients';

export { errorMessage, firstErrorMessage } from '@/lib/formErrors';

const ingredientNameSchema = z
  .string()
  .trim()
  .min(1, 'Name is required.')
  .max(100, 'Name must be 100 characters or fewer.');

export function validateIngredientName(value: string) {
  const result = ingredientNameSchema.safeParse(value);
  return result.success ? undefined : result.error.issues[0]?.message;
}

type IngredientError =
  | { kind: 'field'; field: 'name'; message: string }
  | { kind: 'form'; message: string };

export function describeIngredientError({ error }: { error: unknown }) {
  if (error instanceof ApiError) {
    if (error.status === 400) {
      return {
        kind: 'field',
        field: 'name',
        message: error.fieldErrors.name?.[0] ?? error.title,
      } satisfies IngredientError;
    }
    return { kind: 'form', message: `Could not save ingredient: ${error.title}` } satisfies IngredientError;
  }
  return {
    kind: 'form',
    message: 'Unable to reach the server. Check your connection and try again.',
  } satisfies IngredientError;
}
