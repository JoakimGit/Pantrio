import { z } from 'zod';
import { ApiError } from '@/api/client';
import type { Tag } from '@/api/tags';

export { errorMessage, firstErrorMessage } from '@/lib/formErrors';

const tagNameSchema = z
  .string()
  .trim()
  .min(1, 'Name is required.')
  .max(100, 'Name must be 100 characters or fewer.');

export function validateTagName(value: string) {
  const result = tagNameSchema.safeParse(value);
  return result.success ? undefined : result.error.issues[0]?.message;
}

export function describeTagError(error: unknown, tags: ReadonlyArray<Tag>) {
  if (error instanceof ApiError) {
    if (error.status === 409) {
      const existing = error.existingId ? tags.find((tag) => tag.id === error.existingId) : undefined;
      if (existing) {
        return { form: `A tag named "${existing.name}" already exists.` };
      }
      return { form: error.detail ?? 'A tag with this name already exists.' };
    }
    if (error.status === 400) {
      return { field: error.fieldErrors.name?.[0] ?? error.title };
    }
    return { form: `Could not save tag: ${error.title}` };
  }
  return { form: 'Unable to reach the server. Check your connection and try again.' };
}
